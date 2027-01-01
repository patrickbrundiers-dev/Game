using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NetTopologySuite.Coverage;
using NetTopologySuite.Features;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;
using NetTopologySuite.Index.Strtree;
using NetTopologySuite.IO.Converters;
using NetTopologySuite.Operation.Overlay;
using NetTopologySuite.Operation.OverlayNG;
using NetTopologySuite.Operation.Polygonize;
using NetTopologySuite.Simplify;
using WorldDominion.Contracts;

namespace WorldDominion.MapTools.Building;

/// <summary>Turns modern administrative areas and a scenario source into the provinces of a scenario.</summary>
public static class MapBuilder
{
    /// <summary>Simplification in degrees for provinces in and around Europe.</summary>
    private const double DetailedTolerance = 0.02;

    /// <summary>Simplification in degrees for the rest of the world.</summary>
    private const double OverviewTolerance = 0.08;

    /// <summary>Islands below this size in square degrees are dropped if the province has more land.</summary>
    private const double SmallestIsland = 0.003;

    /// <summary>Lakes below this size in square degrees are left out.</summary>
    private const double SmallestLake = 0.25;

    /// <summary>Gaps between provinces below this size in square degrees are drawing errors, larger ones are water.</summary>
    private const double LargestSliver = 0.01;

    private const double EarthRadiusKilometres = 6371.0088;

    private static readonly Envelope DetailedArea = new(-25, 60, 34, 72);
    private static readonly PrecisionModel Grid = new(GeoPoint.UnitsPerDegree);
    private static readonly GeometryFactory Factory = new(Grid, 4326);

    private static readonly JsonSerializerOptions GeoJsonOptions = new()
    {
        Converters = { new GeoJsonConverterFactory(Factory) },
    };

    /// <summary>Builds the scenario. The same input always gives the same result.</summary>
    /// <param name="scenarioSource">Hand-written scenario source.</param>
    /// <param name="areas">GeoJSON named in the scenario source. Its checksum must match.</param>
    /// <param name="lakes">Lake GeoJSON named in the scenario source. Its checksum must match.</param>
    /// <param name="log">Receives progress messages.</param>
    /// <param name="cancellationToken">Stops the build between steps.</param>
    /// <exception cref="MapBuildException">The input is incomplete or contradictory.</exception>
    public static WorldData Build(
        Stream scenarioSource,
        Stream areas,
        Stream lakes,
        TextWriter log,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(log);
        var source = ScenarioSource.Read(scenarioSource);
        var lakePolygons = ReadLakes(lakes, source.Lakes.Sha256);
        var parts = Assign(source, ReadAreas(areas, source.Source.Sha256));
        log.WriteLine($"{parts.Count} provinces assigned.");
        cancellationToken.ThrowIfCancellationRequested();

        var ids = parts.Keys.ToArray();
        var unknown = source.Industry.Keys.Concat(source.Populations.Keys).Concat(source.Deposits.Values.SelectMany(places => places.Keys))
            .Concat(source.Transfers.Select(transfer => transfer.Province))
            .Except(ids.Select(id => id.Value)).ToArray();
        if (unknown.Length > 0)
        {
            throw new MapBuildException($"Industry, population, deposits or transfers in unknown provinces: {string.Join(", ", unknown)}.");
        }

        var rough = ids.Select(id => UnaryUnionNG.Union(parts[id].Shapes, Factory, Grid)).ToArray();
        cancellationToken.ThrowIfCancellationRequested();

        var clean = RemoveGapsAndOverlaps(rough, log);
        for (var i = 0; i < ids.Length; i++)
        {
            if (clean[i].IsEmpty)
            {
                throw new MapBuildException($"{ids[i]} has no area left after cleaning.");
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var tolerances = clean.Select(shape =>
            DetailedArea.Contains(shape.EnvelopeInternal.Centre) ? DetailedTolerance : OverviewTolerance).ToArray();
        var simple = CoverageSimplifier.Simplify(clean, tolerances);
        if (!CoverageValidator.IsValid(simple))
        {
            throw new MapBuildException("The simplified provinces overlap or have gaps.");
        }

        var start = ParseDate(source.StartDate);
        var population = Populate(source, [.. ids.Select((id, i) => (id.Value, parts[id].Country.Value, AreaOf(clean[i])))]);
        var regions = source.PopulationRegions.SelectMany(region => region.Areas.Select(area => (area, region.Id)))
            .ToDictionary(entry => entry.area, entry => new PopulationRegionId(entry.Id));
        var split = source.Rules.Where(rule => rule.WasOneProvince).Select(rule => rule.Source).ToHashSet();
        var known = ids.Select(id => id.Value).ToHashSet();
        if (source.Land?.Fortifications.Keys.FirstOrDefault(id => !known.Contains(id)) is { } lost)
        {
            throw new MapBuildException($"There are fortifications in unknown province '{lost}'.");
        }

        var geometries = ids.Select((id, i) => new ProvinceGeometry(id, ToPolygons(simple[i]))).ToArray();
        log.WriteLine($"{geometries.Sum(CountPoints)} points after simplification.");
        return new WorldData(
            source.Id,
            source.Name,
            start,
            [.. source.Countries.Select(country => ToDefinition(country, start, FindCapitalProvince(country)))
                .OrderBy(country => country.Id)],
            [.. ids.Select((id, i) => new ProvinceDefinition(
                id, parts[id].Name, AreaOf(clean[i]), source.Industry.GetValueOrDefault(id.Value), population[id.Value],
                [.. source.Deposits.Where(deposit => deposit.Value.ContainsKey(id.Value))
                    .Select(deposit => new GoodAmount(new(deposit.Key), deposit.Value[id.Value])).OrderBy(deposit => deposit.Good)],
                FindRegion(id), FindLand(id) is { } land ? new TerrainId(land[0]) : null, FindLand(id)?[1] ?? "",
                source.Land?.Fortifications.GetValueOrDefault(id.Value) ?? 0,
                split.Contains(parts[id].Area) ? new ProvinceId($"province.{Slug(parts[id].Area)}") : null))],
            [.. ids.Select(id => new ProvinceOwnership(id, parts[id].Country, start))
                .Concat(source.Transfers.Select(transfer =>
                    new ProvinceOwnership(new(transfer.Province), new(transfer.Country), ParseDate(transfer.From))))
                .OrderBy(entry => entry.Province).ThenBy(entry => entry.ValidFrom)],
            geometries,
            lakePolygons,
            SeaBuilder.Build(source.Seas, geometries),
            [.. source.Straits.OrderBy(strait => strait.First, StringComparer.Ordinal).ThenBy(strait => strait.Second, StringComparer.Ordinal)
                .Select(strait => new StraitDefinition(
                    new(strait.First), new(strait.Second), [.. strait.Guards.Select(guard => new ProvinceId(guard)).Order()]))],
            new FactoryDefinition(source.Factory.Cost, ToAmounts(source.Factory.Materials)),
            [.. source.Goods.Select(good => new GoodDefinition(new(good.Id), good.Name, good.Price, good.Work, ToAmounts(good.Inputs)))],
            [.. source.UnitTypes.Select(type => new UnitTypeDefinition(
                    new(type.Id),
                    type.Name,
                    type.Symbol,
                    type.KilometresPerDay,
                    type.Attack,
                    type.Defense,
                    type.Cost,
                    type.DivisionName,
                    type.DivisionShortName,
                    type.Soldiers,
                    ToAmounts(type.Equipment),
                    ToAmounts(type.DailyNeeds),
                    type.Protection,
                    type.Requires is { } requires ? new TechnologyId(requires) : null,
                    type.Successor is { } successor ? new UnitTypeId(successor) : null,
                    type.Range))
                .OrderBy(type => type.Id)],
            [.. source.Divisions.Select((division, i) => new DivisionDefinition(
                new(i + 1), division.Name, division.ShortName, new(division.Type), new(division.Country), new(division.Province)))],
            [.. source.Treaties.Select(treaty => new TreatyDefinition(
                    treaty.Kind,
                    new(treaty.First),
                    new(treaty.Second),
                    treaty.From is null ? start : ParseDate(treaty.From),
                    treaty.Until is null ? null : ParseDate(treaty.Until)))
                .OrderBy(treaty => treaty.From)],
            [.. source.Goals.Select(goal => new WarGoal(new(goal.Country), new(goal.Target), ParseDate(goal.From)))
                .OrderBy(goal => goal.From)],
            [.. source.Technologies.OrderBy(technology => technology.Year).Select(technology => new TechnologyDefinition(
                new(technology.Id),
                technology.Name,
                technology.Text,
                technology.Branch,
                technology.Year,
                technology.Cost,
                [.. technology.Requires.Select(required => new TechnologyId(required))],
                [.. technology.Effects.Select(effect => new ResearchEffect(effect.Kind, effect.Units, effect.Percent))],
                [.. (technology.Origins ?? new Dictionary<string, int>()).Select(origin => new TechnologyOrigin(new(origin.Key), origin.Value))],
                technology.National))],
            [.. source.PopulationRegions.OrderBy(region => region.Id, StringComparer.Ordinal).Select(region => new PopulationRegion(
                new(region.Id), region.Name, [.. region.Growth.Select(growth => new GrowthRate(growth[0], growth[1]))]))],
            source.Order is { } order ? new WorldOrder(ParseDate(order.From), order.GreatPowers) : null,
            source.Land is { } rules ? ToDefinition(rules, known) : null,
            source.Events?.ToRules(),
            source.Finance?.ToRules(),
            source.Politics?.ToRules(),
            source.Colonies?.Select(colony => colony.ToDefinition()).OrderBy(colony => colony.Country).ToArray(),
            source.Dependencies?.Select(entry => entry.ToDefinition()).OrderBy(entry => entry.Subject).ToArray());

        // Every province needs an entry, so that a new border does not silently make land open.
        string[]? FindLand(ProvinceId id) =>
            source.Land is null ? null
            : source.Land.Provinces.TryGetValue(id.Value, out var entry) && entry.Length == 2 ? entry
            : throw new MapBuildException($"No terrain and climate for '{id}'.");

        // Coastlines are simplified, so a harbour city can lie a little outside. The nearest province of the country is right.
        PopulationRegionId FindRegion(ProvinceId id) => regions.TryGetValue(parts[id].Area, out var region)
            ? region
            : throw new MapBuildException($"No population region for areas of '{parts[id].Area}'.");

        ProvinceId FindCapitalProvince(SourceCountry country)
        {
            var capital = Factory.CreatePoint(new Coordinate(country.Capital.Longitude, country.Capital.Latitude));
            var colony = source.Colonies?.FirstOrDefault(colony => colony.Country == country.Id);
            var own = Enumerable.Range(0, ids.Length)
                .Where(i => colony is null ? parts[ids[i]].Country.Value == country.Id : colony.Provinces.Contains(ids[i].Value)).ToArray();
            return own.Length > 0
                ? ids[own.MinBy(i => clean[i].Distance(capital))]
                : throw new MapBuildException($"{country.Id} has no provinces.");
        }
    }

    private sealed record Area(string Iso, string Country, string Region, string? Name, Geometry Shape);

    private static LandDefinition ToDefinition(SourceLand land, HashSet<string> provinces)
    {
        if (land.Rivers.FirstOrDefault(river => river.Length != 2 || !river.All(provinces.Contains)) is { } river)
        {
            throw new MapBuildException($"The river between '{string.Join("' and '", river)}' needs two known provinces.");
        }

        return new LandDefinition(
            [.. land.Terrains.Select(terrain => new TerrainDefinition(
                    new(terrain.Id), terrain.Name, terrain.AttackPenalty, terrain.VehiclePenalty, terrain.MarchPercent))
                .OrderBy(terrain => terrain.Id)],
            [.. land.Weathers.OrderBy(weather => weather.Ground)],
            [.. land.Rivers.Select(pair => pair.Select(id => new ProvinceId(id)).Order().ToArray())
                .Select(pair => new RiverDefinition(pair[0], pair[1])).OrderBy(entry => entry.First).ThenBy(entry => entry.Second)],
            land.RiverPenalty,
            new FortificationDefinition(
                land.Fortification.MostLevels, land.Fortification.PenaltyPerLevel, land.Fortification.Cost, ToAmounts(land.Fortification.Materials)));
    }

    private sealed record Part(CountryId Country, string Name, string Area, List<Geometry> Shapes);

    private static List<Area> ReadAreas(Stream stream, string expectedSha256) =>
        [.. ReadFeatures(stream, expectedSha256).Select(feature =>
        {
            string? Text(string name) => feature.Attributes.GetOptionalValue(name) as string;
            var iso = Text("iso_3166_2") ?? string.Empty;
            return new Area(
                iso,
                Text("adm0_a3") ?? throw new MapBuildException($"Area '{iso}' has no country."),
                Text("region") ?? string.Empty,
                Text("name_de") ?? Text("name"),
                GeometryFixer.Fix(feature.Geometry));
        })];

    private static MapPolygon[] ReadLakes(Stream stream, string expectedSha256) =>
        [.. ReadFeatures(stream, expectedSha256)
            .Select(feature => GeometryFixer.Fix(feature.Geometry))
            .Where(lake => lake.Area >= SmallestLake)
            .Select(lake => NetTopologySuite.Precision.GeometryPrecisionReducer.Reduce(
                TopologyPreservingSimplifier.Simplify(lake, DetailedTolerance), Grid))
            .OrderByDescending(lake => lake.Area)
            .SelectMany(ToPolygons)];

    private static FeatureCollection ReadFeatures(Stream stream, string expectedSha256)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var actual = Convert.ToHexStringLower(SHA256.HashData(buffer.ToArray()));
        if (actual != expectedSha256)
        {
            throw new MapBuildException($"The GeoJSON file has checksum {actual}, expected {expectedSha256}.");
        }

        buffer.Position = 0;
        return JsonSerializer.Deserialize<FeatureCollection>(buffer, GeoJsonOptions)
            ?? throw new MapBuildException("The GeoJSON file is empty.");
    }

    private static SortedDictionary<ProvinceId, Part> Assign(ScenarioSource source, List<Area> areas)
    {
        var countries = source.Countries.Select(country => new CountryId(country.Id)).ToHashSet();
        var rules = source.Rules.ToDictionary(rule => rule.Source);
        var byUnit = source.Overrides
            .SelectMany(entry => entry.Units.Select(unit => (unit, entry))).ToDictionary(x => x.unit, x => x.entry);
        var byRegion = source.Overrides
            .SelectMany(entry => (entry.Regions ?? []).Select(region => (region, entry)))
            .ToDictionary(x => x.region, x => x.entry);
        var parts = new SortedDictionary<ProvinceId, Part>();
        var used = new HashSet<string>();

        void Add(string id, string country, string name, string area, Geometry shape)
        {
            if (shape.IsEmpty)
            {
                return;
            }

            var countryId = new CountryId(country);
            if (!countries.Contains(countryId))
            {
                throw new MapBuildException($"{id} belongs to unknown country {country}.");
            }

            var key = new ProvinceId(id);
            if (!parts.TryGetValue(key, out var part))
            {
                parts.Add(key, part = new Part(countryId, name, area, []));
            }
            else if (part.Country != countryId || part.Name != name)
            {
                throw new MapBuildException($"{id} is defined twice with different values.");
            }

            part.Shapes.Add(shape);
        }

        foreach (var area in areas.Where(area => !source.Exclude.Contains(area.Country)))
        {
            var rest = area.Shape;
            foreach (var cut in source.Cuts.Where(cut => cut.Units.Contains(area.Iso)))
            {
                used.Add(cut.Id);
                var ring = Factory.CreatePolygon(
                    [.. cut.Ring.Append(cut.Ring[0]).Select(point => new Coordinate(point[0], point[1]))]);
                Add(cut.Id, cut.Country, cut.Name, area.Country, OverlayNGRobust.Overlay(rest, ring, SpatialFunction.Intersection));
                rest = OverlayNGRobust.Overlay(rest, ring, SpatialFunction.Difference);
            }

            var regionKey = $"{area.Country}/{area.Region}";
            if (byUnit.TryGetValue(area.Iso, out var entry) || byRegion.TryGetValue(regionKey, out entry))
            {
                used.Add(entry.Id);
                Add(entry.Id, entry.Country, entry.Name, area.Country, rest);
                continue;
            }

            if (!rules.TryGetValue(area.Country, out var rule))
            {
                throw new MapBuildException($"No rule for areas of '{area.Country}'.");
            }

            var (id, name) = rule.Split switch
            {
                "none" => ($"province.{Slug(area.Country)}", rule.Name),
                "unit" => ($"province.{Slug(area.Iso)}", source.Names.GetValueOrDefault(area.Iso) ?? ShortName(area.Name)),
                "region" => ($"province.{Slug(regionKey)}", source.Names.GetValueOrDefault(regionKey) ?? area.Region),
                _ => throw new MapBuildException($"Unknown split '{rule.Split}' for '{area.Country}'."),
            };
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new MapBuildException($"{id} has no name.");
            }

            // Several source areas can share one code. They become one province under the first name.
            Add(id, rule.Country, parts.TryGetValue(new ProvinceId(id), out var known) ? known.Name : name, area.Country, rest);
        }

        var unused = source.Overrides.Select(o => o.Id).Concat(source.Cuts.Select(c => c.Id)).Except(used).ToArray();
        return unused.Length == 0
            ? parts
            : throw new MapBuildException($"These entries matched no area: {string.Join(", ", unused)}.");
    }

    /// <summary>
    /// Cuts all outlines at their crossings, rebuilds the faces between them and gives each face to one province.
    /// Afterwards neighbours share exactly the same points.
    /// </summary>
    private static Geometry[] RemoveGapsAndOverlaps(Geometry[] shapes, TextWriter log)
    {
        var lines = UnaryUnionNG.Union(shapes.Select(shape => shape.Boundary), Factory, Grid);
        var polygonizer = new Polygonizer();
        polygonizer.Add(lines);

        var index = new STRtree<int>();
        for (var i = 0; i < shapes.Length; i++)
        {
            // Splitting into polygons keeps the search boxes small.
            for (var n = 0; n < shapes[i].NumGeometries; n++)
            {
                index.Insert(shapes[i].GetGeometryN(n).EnvelopeInternal, i);
            }
        }

        var faces = shapes.Select(_ => new List<Geometry>()).ToArray();
        var slivers = 0;
        var prepared = shapes.Select(NetTopologySuite.Geometries.Prepared.PreparedGeometryFactory.Prepare).ToArray();
        foreach (var face in polygonizer.GetPolygons())
        {
            var point = face.InteriorPoint;
            var candidates = index.Query(face.EnvelopeInternal).Distinct().Order().ToArray();
            var owner = Array.FindIndex(candidates, i => prepared[i].Contains(point));
            if (owner < 0 && face.Area < LargestSliver)
            {
                // A gap between modern borders: give it to the province that shares the longest border with it.
                slivers++;
                var shared = candidates.Select(i => face.Boundary.Intersection(shapes[i].Boundary).Length).ToArray();
                owner = shared.Length > 0 && shared.Max() > 0 ? Array.IndexOf(shared, shared.Max()) : -1;
            }

            if (owner >= 0)
            {
                faces[candidates[owner]].Add(face);
            }
        }

        log.WriteLine($"{slivers} slivers closed.");
        return [.. faces.Select(DropSmallIslands)];
    }

    private static Geometry DropSmallIslands(List<Geometry> faces)
    {
        if (faces.Count == 0)
        {
            return Factory.CreatePolygon();
        }

        var union = NetTopologySuite.Coverage.CoverageUnion.Union([.. faces]);
        var polygons = Enumerable.Range(0, union.NumGeometries).Select(union.GetGeometryN).ToArray();
        var kept = polygons.Where(polygon => polygon.Area >= SmallestIsland).ToArray();
        return Factory.BuildGeometry(kept.Length > 0 ? kept : [polygons.MaxBy(polygon => polygon.Area)!]);
    }

    private static MapPolygon[] ToPolygons(Geometry geometry) =>
        [.. Enumerable.Range(0, geometry.NumGeometries)
            .Select(geometry.GetGeometryN)
            .OfType<Polygon>()
            .OrderByDescending(polygon => polygon.Area)
            .Select(polygon => new MapPolygon(
                ToRing(polygon.ExteriorRing),
                [.. polygon.InteriorRings.Select(ToRing)]))];

    private static GeoPoint[] ToRing(LineString ring) =>
        [.. ring.Coordinates.Take(ring.NumPoints - 1).Select(point => new GeoPoint(
            (int)Math.Round(point.X * GeoPoint.UnitsPerDegree),
            (int)Math.Round(point.Y * GeoPoint.UnitsPerDegree)))];

    private static int CountPoints(ProvinceGeometry geometry) =>
        geometry.Polygons.Sum(polygon => polygon.Shell.Count + polygon.Holes.Sum(hole => hole.Count));

    /// <summary>Area on a sphere, in square kilometres.</summary>
    private static int AreaOf(Geometry geometry)
    {
        static double Ring(LineString ring)
        {
            var points = ring.Coordinates;
            var sum = 0.0;
            for (var i = 0; i < points.Length - 1; i++)
            {
                sum += double.DegreesToRadians(points[i + 1].X - points[i].X)
                    * (2 + Math.Sin(double.DegreesToRadians(points[i].Y)) + Math.Sin(double.DegreesToRadians(points[i + 1].Y)));
            }

            return Math.Abs(sum) / 2 * EarthRadiusKilometres * EarthRadiusKilometres;
        }

        var area = Enumerable.Range(0, geometry.NumGeometries).Select(i => (Polygon)geometry.GetGeometryN(i))
            .Sum(polygon => Ring(polygon.ExteriorRing) - polygon.InteriorRings.Sum(Ring));
        return Math.Max(1, (int)Math.Round(area));
    }

    private static CountryDefinition ToDefinition(SourceCountry country, GameTime start, ProvinceId capital) => new(
        new(country.Id),
        country.Name,
        country.OfficialName,
        country.Government,
        country.Capital,
        int.Parse(country.Color.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture),
        country.Playable,
        capital,
        new AiProfile(country.Aggression, country.ExpansionFrom is null ? start : ParseDate(country.ExpansionFrom)),
        new ResearchProfile(country.KnownUntil, country.Strengths ?? []),
        country.Economy,
        country.Form);

    private static GoodAmount[] ToAmounts(IReadOnlyDictionary<string, int> goods) =>
        [.. goods.Select(entry => new GoodAmount(new(entry.Key), entry.Value)).OrderBy(entry => entry.Good)];

    /// <summary>
    /// Spreads the population of a country over the provinces without a number of their own. Large areas and above all
    /// industry attract people, but wide empty lands do not.
    /// </summary>
    private static Dictionary<string, int> Populate(ScenarioSource source, (string Id, string Country, int Area)[] provinces)
    {
        const int UsefulArea = 40_000;
        const int AreaPerFactory = 8_000;
        var result = new Dictionary<string, int>(source.Populations);
        foreach (var country in source.Countries)
        {
            var rest = provinces.Where(province => province.Country == country.Id && !result.ContainsKey(province.Id))
                .Select(province => (province.Id, Weight: Math.Min(province.Area, UsefulArea) + 1L
                    + (source.Industry.GetValueOrDefault(province.Id) * AreaPerFactory)))
                .ToArray();
            var total = rest.Sum(province => province.Weight);
            foreach (var (id, weight) in rest)
            {
                result.Add(id, (int)(country.Population * weight / total));
            }
        }

        return result;
    }

    private static GameTime ParseDate(string text) =>
        GameTime.FromDateTime(DateTime.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture));

    /// <summary>Turns a code of the source data into the last part of an ID.</summary>
    private static string Slug(string code)
    {
        var result = new StringBuilder();
        foreach (var c in code.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                result.Append(c);
            }
            else if (c == '/')
            {
                result.Append('.');
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark
                && result.Length > 0 && result[^1] is not ('-' or '.'))
            {
                result.Append('-');
            }
        }

        return result.ToString().Trim('-');
    }

    /// <summary>Removes words such as "Kanton" that add nothing on a map.</summary>
    private static string? ShortName(string? name)
    {
        string[] prefixes = ["Kanton ", "Qark ", "Gespanschaft ", "Autonomer Kreis der ", "Republik ", "Kreis ", "Bezirk "];
        var prefix = prefixes.FirstOrDefault(p => name?.StartsWith(p, StringComparison.Ordinal) == true);
        name = prefix is null ? name : name![prefix.Length..];
        return name?.EndsWith(" län", StringComparison.Ordinal) == true ? name[..^4].TrimEnd('s') : name;
    }
}
