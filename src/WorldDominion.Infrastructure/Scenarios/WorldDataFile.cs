using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using WorldDominion.Contracts;

namespace WorldDominion.Infrastructure.Scenarios;

/// <summary>
/// Reads and writes scenario files. The format is JSON with one entry per line, so that changes stay reviewable.
/// Rings are flat number lists: longitude, latitude, longitude, latitude and so on.
/// </summary>
public static class WorldDataFile
{
    /// <summary>Version of the file format.</summary>
    public const int FormatVersion = 16;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private sealed record FileModel(
        int FormatVersion,
        string Id,
        string Name,
        string StartDate,
        IReadOnlyList<CountryModel> Countries,
        IReadOnlyList<ProvinceModel> Provinces,
        IReadOnlyList<IReadOnlyList<int[]>> Lakes,
        IReadOnlyList<SeaModel> Seas,
        IReadOnlyList<StraitModel> Straits,
        FactoryModel Factory,
        IReadOnlyList<GoodModel> Goods,
        IReadOnlyList<UnitTypeModel> UnitTypes,
        IReadOnlyList<DivisionModel> Divisions,
        IReadOnlyList<TreatyModel> Treaties,
        IReadOnlyList<GoalModel> Goals,
        IReadOnlyList<TechnologyModel> Technologies,
        IReadOnlyList<PopulationRegionModel> PopulationRegions,
        OrderModel? Order,
        LandModel? Land,
        EventRulesModel? Events,
        FinanceRulesModel? Finance,
        PoliticsRulesModel? Politics,
        IReadOnlyList<ColonyModel>? Colonies,
        IReadOnlyList<DependencyModel>? Dependencies);

    private sealed record LandModel(
        IReadOnlyList<TerrainModel> Terrains,
        IReadOnlyList<WeatherDefinition> Weathers,
        IReadOnlyList<string[]> Rivers,
        int RiverPenalty,
        FortificationModel Fortification);

    private sealed record TerrainModel(string Id, string Name, int AttackPenalty, int VehiclePenalty, int MarchPercent);

    private sealed record FortificationModel(int MostLevels, int PenaltyPerLevel, int Cost, IReadOnlyDictionary<string, int> Materials);

    /// <summary>Growth is a list of years, each with its rate.</summary>
    private sealed record PopulationRegionModel(string Id, string Name, IReadOnlyList<int[]> Growth);

    private sealed record OrderModel(string From, int GreatPowers);

    private sealed record TechnologyModel(
        string Id,
        string Name,
        string Text,
        ResearchBranch Branch,
        int Year,
        int Cost,
        IReadOnlyList<string> Requires,
        IReadOnlyList<EffectModel> Effects,
        IReadOnlyList<OriginModel> Origins,
        bool National);

    private sealed record OriginModel(string Country, int Year);

    private sealed record EffectModel(ResearchEffectKind Kind, UnitClass? Units, int Percent);

    private sealed record CountryModel(
        string Id,
        string Name,
        string OfficialName,
        string Government,
        CapitalDefinition Capital,
        string Color,
        bool Playable,
        string CapitalProvince,
        int Aggression,
        string ExpansionFrom,
        int KnownUntil,
        IReadOnlyList<ResearchBranch> Strengths,
        EconomyMode Economy,
        NameForm Form);

    private sealed record ProvinceModel(
        string Id,
        string Name,
        int Area,
        int Industry,
        int Population,
        string? Region,
        string? Terrain,
        string Climate,
        int Fortification,
        string? Formerly,
        IReadOnlyDictionary<string, int> Deposits,
        IReadOnlyList<OwnerModel> Owners,
        IReadOnlyList<IReadOnlyList<int[]>> Polygons);

    private sealed record UnitTypeModel(
        string Id,
        string Name,
        UnitSymbol Symbol,
        int KilometresPerDay,
        int Attack,
        int Defense,
        int Cost,
        string DivisionName,
        string DivisionShortName,
        int Soldiers,
        IReadOnlyDictionary<string, int> Equipment,
        IReadOnlyDictionary<string, int> DailyNeeds,
        int Protection,
        string? Requires,
        string? Successor,
        int Range);

    private sealed record SeaModel(
        string Id,
        string Name,
        int[] Centre,
        IReadOnlyList<string> Links,
        IReadOnlyList<string> Coasts,
        IReadOnlyList<IReadOnlyList<int[]>> Polygons);

    private sealed record StraitModel(string First, string Second, IReadOnlyList<string> Guards);

    private sealed record FactoryModel(int Cost, IReadOnlyDictionary<string, int> Materials);

    private sealed record GoodModel(string Id, string Name, int Price, int Work, IReadOnlyDictionary<string, int> Inputs);

    private sealed record DivisionModel(int Id, string Name, string ShortName, string Type, string Country, string Province);

    private sealed record TreatyModel(TreatyKind Kind, string First, string Second, string From, string? Until);

    private sealed record GoalModel(string Country, string Target, string From);

    private sealed record OwnerModel(string Country, string From);

    /// <summary>Reads and validates a scenario.</summary>
    /// <exception cref="WorldDataException">The file is damaged or contradicts itself.</exception>
    public static WorldData Read(Stream stream)
    {
        WorldData world;
        try
        {
            var file = JsonSerializer.Deserialize<FileModel>(stream, Options)
                ?? throw new WorldDataException("The scenario file is empty.");
            if (file.FormatVersion != FormatVersion)
            {
                throw new WorldDataException(
                    $"The scenario file has format {file.FormatVersion}, but this game reads format {FormatVersion}.");
            }

            world = ToWorldData(file);
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or FormatException)
        {
            throw new WorldDataException($"The scenario file is damaged: {exception.Message}", exception);
        }

        WorldDataValidator.Validate(world);
        return world;
    }

    /// <summary>Validates a scenario and writes it. Equal data always gives identical bytes.</summary>
    public static void Write(Stream stream, WorldData world)
    {
        WorldDataValidator.Validate(world);
        using var writer = new StreamWriter(stream, leaveOpen: true) { NewLine = "\n" };
        writer.WriteLine("{");
        writer.WriteLine($"\"formatVersion\":{FormatVersion},");
        writer.WriteLine($"\"id\":{Json(world.ScenarioId)},");
        writer.WriteLine($"\"name\":{Json(world.Name)},");
        writer.WriteLine($"\"startDate\":{Json(FormatDate(world.StartTime))},");
        WriteList(writer, "countries", world.Countries.OrderBy(country => country.Id).Select(ToModel));
        writer.WriteLine(",");

        var geometries = world.Geometries.ToDictionary(geometry => geometry.Province);
        var owners = world.Ownerships.ToLookup(entry => entry.Province);
        WriteList(writer, "provinces", world.Provinces.OrderBy(province => province.Id)
            .Select(province => ToModel(province, owners[province.Id], geometries[province.Id])));
        writer.WriteLine(",");
        WriteList(writer, "lakes", world.Lakes.Select(ToModel));
        writer.WriteLine(",");
        WriteList(writer, "seas", world.Seas.Select(zone => new SeaModel(
            zone.Id.Value,
            zone.Name,
            [zone.Centre.Longitude, zone.Centre.Latitude],
            [.. zone.Links.Select(link => link.Value)],
            [.. zone.Coasts.Select(coast => coast.Value)],
            [.. zone.Shapes.Select(ToModel)])));
        writer.WriteLine(",");
        WriteList(writer, "straits", world.Straits.Select(strait => new StraitModel(
            strait.First.Value, strait.Second.Value, [.. strait.Guards.Select(guard => guard.Value)])));
        writer.WriteLine(",");
        writer.WriteLine($"\"factory\":{Json(new FactoryModel(world.Factory.Cost, ToModel(world.Factory.Materials)))},");
        WriteList(writer, "goods", world.Goods.Select(good => new GoodModel(
            good.Id.Value, good.Name, good.Price, good.Work, ToModel(good.Inputs))));
        writer.WriteLine(",");
        WriteList(writer, "unitTypes", world.UnitTypes.OrderBy(type => type.Id)
            .Select(type => new UnitTypeModel(
                type.Id.Value,
                type.Name,
                type.Symbol,
                type.KilometresPerDay,
                type.Attack,
                type.Defense,
                type.Cost,
                type.DivisionName,
                type.DivisionShortName,
                type.Soldiers,
                ToModel(type.Equipment),
                ToModel(type.DailyNeeds),
                type.Protection,
                type.Requires?.Value,
                type.Successor?.Value,
                type.Range)));
        writer.WriteLine(",");
        WriteList(writer, "divisions", world.Divisions.OrderBy(division => division.Id)
            .Select(division => new DivisionModel(
                division.Id.Value,
                division.Name,
                division.ShortName,
                division.Type.Value,
                division.Owner.Value,
                division.Location.Value)));
        writer.WriteLine(",");
        WriteList(writer, "treaties", world.Treaties.Select(treaty => new TreatyModel(
            treaty.Kind,
            treaty.First.Value,
            treaty.Second.Value,
            FormatDate(treaty.From),
            treaty.Until is { } until ? FormatDate(until) : null)));
        writer.WriteLine(",");
        WriteList(writer, "goals", world.Goals.Select(goal => new GoalModel(
            goal.Country.Value, goal.Target.Value, FormatDate(goal.From))));
        writer.WriteLine(",");
        WriteList(writer, "technologies", world.Technologies.Select(technology => new TechnologyModel(
            technology.Id.Value,
            technology.Name,
            technology.Text,
            technology.Branch,
            technology.Year,
            technology.Cost,
            [.. technology.Requires.Select(required => required.Value)],
            [.. technology.Effects.Select(effect => new EffectModel(effect.Kind, effect.Units, effect.Percent))],
            [.. technology.Origins.Select(origin => new OriginModel(origin.Country.Value, origin.Year))],
            technology.IsNational)));
        writer.WriteLine(",");
        WriteList(writer, "populationRegions", world.PopulationRegions.OrderBy(region => region.Id).Select(region => new PopulationRegionModel(
            region.Id.Value, region.Name, [.. region.Growth.Select(growth => new[] { growth.Year, growth.Rate })])));
        writer.WriteLine(",");
        writer.WriteLine($"\"order\":{Json(world.Order is { } order ? new OrderModel(FormatDate(order.From), order.GreatPowers) : null)},");
        writer.WriteLine($"\"land\":{Json(world.Land is { } land ? ToModel(land) : null)},");
        writer.WriteLine($"\"events\":{Json(world.Events is { } events ? EventRulesModel.From(events) : null)},");
        writer.WriteLine($"\"finance\":{Json(world.Finance is { } finance ? FinanceRulesModel.From(finance) : null)},");
        writer.WriteLine($"\"politics\":{Json(world.Politics is { } politics ? PoliticsRulesModel.From(politics) : null)},");
        writer.WriteLine($"\"colonies\":{Json(world.Colonies?.Select(ColonyModel.Create).ToArray())},");
        writer.WriteLine($"\"dependencies\":{Json(world.Dependencies?.Select(entry => new DependencyModel(entry.Subject.Value, entry.Overlord.Value, entry.Autonomy)).ToArray())}");
        writer.WriteLine("}");
    }

    private static void WriteList<T>(StreamWriter writer, string name, IEnumerable<T> items)
    {
        writer.WriteLine($"\"{name}\":[");
        writer.WriteLine(string.Join(",\n", items.Select(Json)));
        writer.Write("]");
    }

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, Options);

    private static WorldData ToWorldData(FileModel file) => new(
        file.Id,
        file.Name,
        ParseDate(file.StartDate),
        [.. file.Countries.Select(ToDefinition).OrderBy(country => country.Id)],
        [.. file.Provinces.Select(province => new ProvinceDefinition(
                new(province.Id), province.Name, province.Area, province.Industry, province.Population, ToAmounts(province.Deposits),
                province.Region is { } region ? new PopulationRegionId(region) : null,
                province.Terrain is { } terrain ? new TerrainId(terrain) : null, province.Climate, province.Fortification,
                province.Formerly is { } former ? new ProvinceId(former) : null))
            .OrderBy(province => province.Id)],
        [.. file.Provinces.SelectMany(province => province.Owners.Select(owner =>
                new ProvinceOwnership(new(province.Id), new(owner.Country), ParseDate(owner.From))))
            .OrderBy(entry => entry.Province).ThenBy(entry => entry.ValidFrom)],
        [.. file.Provinces.Select(province => new ProvinceGeometry(
                new(province.Id),
                [.. province.Polygons.Select(ToPolygon)]))
            .OrderBy(geometry => geometry.Province)],
        [.. file.Lakes.Select(ToPolygon)],
        [.. file.Seas.Select(zone => new SeaZoneDefinition(
            new(zone.Id),
            zone.Name,
            ToRing(zone.Centre) is [var centre] ? centre : throw new FormatException($"The centre of {zone.Id} is not one point."),
            [.. zone.Polygons.Select(ToPolygon)],
            [.. zone.Links.Select(link => new SeaZoneId(link))],
            [.. zone.Coasts.Select(coast => new ProvinceId(coast))]))],
        [.. file.Straits.Select(strait => new StraitDefinition(
            new(strait.First), new(strait.Second), [.. strait.Guards.Select(guard => new ProvinceId(guard))]))],
        new FactoryDefinition(file.Factory.Cost, ToAmounts(file.Factory.Materials)),
        [.. file.Goods.Select(good => new GoodDefinition(new(good.Id), good.Name, good.Price, good.Work, ToAmounts(good.Inputs)))],
        [.. file.UnitTypes.Select(type => new UnitTypeDefinition(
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
        [.. file.Divisions.Select(division => new DivisionDefinition(
                new(division.Id),
                division.Name,
                division.ShortName,
                new(division.Type),
                new(division.Country),
                new(division.Province)))
            .OrderBy(division => division.Id)],
        [.. file.Treaties.Select(treaty => new TreatyDefinition(
            treaty.Kind,
            new(treaty.First),
            new(treaty.Second),
            ParseDate(treaty.From),
            treaty.Until is null ? null : ParseDate(treaty.Until)))],
        [.. file.Goals.Select(goal => new WarGoal(new(goal.Country), new(goal.Target), ParseDate(goal.From)))],
        [.. file.Technologies.Select(technology => new TechnologyDefinition(
            new(technology.Id),
            technology.Name,
            technology.Text,
            technology.Branch,
            technology.Year,
            technology.Cost,
            [.. technology.Requires.Select(required => new TechnologyId(required))],
            [.. technology.Effects.Select(effect => new ResearchEffect(effect.Kind, effect.Units, effect.Percent))],
            [.. technology.Origins.Select(origin => new TechnologyOrigin(new(origin.Country), origin.Year))],
            technology.National))],
        [.. file.PopulationRegions.Select(region => new PopulationRegion(
                new(region.Id),
                region.Name,
                [.. region.Growth.Select(growth => growth is [var year, var rate]
                    ? new GrowthRate(year, rate)
                    : throw new FormatException($"The growth of {region.Id} is not a list of years and rates."))]))
            .OrderBy(region => region.Id)],
        file.Order is { } order ? new WorldOrder(ParseDate(order.From), order.GreatPowers) : null,
        file.Land is { } land ? ToDefinition(land) : null,
        file.Events?.ToRules(),
        file.Finance?.ToRules(),
        file.Politics?.ToRules(),
        file.Colonies?.Select(colony => colony.ToDefinition()).OrderBy(colony => colony.Country).ToArray(),
        file.Dependencies?.Select(dependency => dependency.ToDefinition()).OrderBy(dependency => dependency.Subject).ToArray());

    private static LandDefinition ToDefinition(LandModel land) => new(
        [.. land.Terrains.Select(terrain => new TerrainDefinition(
                new(terrain.Id), terrain.Name, terrain.AttackPenalty, terrain.VehiclePenalty, terrain.MarchPercent))
            .OrderBy(terrain => terrain.Id)],
        [.. land.Weathers.OrderBy(weather => weather.Ground)],
        [.. land.Rivers.Select(river => river is [var first, var second]
                ? new RiverDefinition(new(first), new(second))
                : throw new FormatException("A river needs two provinces."))
            .OrderBy(river => river.First).ThenBy(river => river.Second)],
        land.RiverPenalty,
        new FortificationDefinition(
            land.Fortification.MostLevels, land.Fortification.PenaltyPerLevel, land.Fortification.Cost, ToAmounts(land.Fortification.Materials)));

    private static LandModel ToModel(LandDefinition land) => new(
        [.. land.Terrains.Select(terrain => new TerrainModel(
            terrain.Id.Value, terrain.Name, terrain.AttackPenalty, terrain.VehiclePenalty, terrain.MarchPercent))],
        land.Weathers,
        [.. land.Rivers.Select(river => new[] { river.First.Value, river.Second.Value })],
        land.RiverPenalty,
        new FortificationModel(
            land.Fortification.MostLevels, land.Fortification.PenaltyPerLevel, land.Fortification.Cost, ToModel(land.Fortification.Materials)));

    private static CountryDefinition ToDefinition(CountryModel country) => new(
        new(country.Id),
        country.Name,
        country.OfficialName,
        country.Government,
        country.Capital,
        country.Color is ['#', _, _, _, _, _, _]
            ? int.Parse(country.Color.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)
            : throw new FormatException($"'{country.Color}' is not a colour of the form #rrggbb."),
        country.Playable,
        new(country.CapitalProvince),
        new AiProfile(country.Aggression, ParseDate(country.ExpansionFrom)),
        new ResearchProfile(country.KnownUntil, country.Strengths),
        country.Economy,
        country.Form);

    private static GoodAmount[] ToAmounts(IReadOnlyDictionary<string, int> goods) =>
        [.. goods.Select(entry => new GoodAmount(new(entry.Key), entry.Value)).OrderBy(entry => entry.Good)];

    private static SortedDictionary<string, int> ToModel(IReadOnlyList<GoodAmount> goods) =>
        new(goods.ToDictionary(entry => entry.Good.Value, entry => entry.Amount), StringComparer.Ordinal);

    private static CountryModel ToModel(CountryDefinition country) => new(
        country.Id.Value,
        country.Name,
        country.OfficialName,
        country.Government,
        country.Capital,
        $"#{country.ColorRgb:x6}",
        country.Playable,
        country.CapitalProvince.Value,
        country.Ai.Aggression,
        FormatDate(country.Ai.ExpansionFrom),
        country.Research.KnownUntil,
        country.Research.Strengths,
        country.Economy,
        country.Form);

    private static ProvinceModel ToModel(
        ProvinceDefinition province,
        IEnumerable<ProvinceOwnership> owners,
        ProvinceGeometry geometry) => new(
        province.Id.Value,
        province.Name,
        province.AreaSquareKilometres,
        province.Industry,
        province.Population,
        province.Region?.Value,
        province.Terrain?.Value,
        province.Climate,
        province.Fortification,
        province.Formerly?.Value,
        ToModel(province.Deposits),
        [.. owners.OrderBy(entry => entry.ValidFrom)
            .Select(entry => new OwnerModel(entry.Country.Value, FormatDate(entry.ValidFrom)))],
        [.. geometry.Polygons.Select(ToModel)]);

    private static IReadOnlyList<int[]> ToModel(MapPolygon polygon) =>
        [Flatten(polygon.Shell), .. polygon.Holes.Select(Flatten)];

    private static MapPolygon ToPolygon(IReadOnlyList<int[]> rings) => rings.Count > 0
        ? new MapPolygon(ToRing(rings[0]), [.. rings.Skip(1).Select(ToRing)])
        : throw new FormatException("A polygon has no rings.");

    private static GeoPoint[] ToRing(int[] numbers)
    {
        if (numbers.Length % 2 != 0)
        {
            throw new FormatException("A ring has a longitude without a latitude.");
        }

        var ring = new GeoPoint[numbers.Length / 2];
        for (var i = 0; i < ring.Length; i++)
        {
            ring[i] = new GeoPoint(numbers[2 * i], numbers[(2 * i) + 1]);
        }

        return ring;
    }

    private static int[] Flatten(IReadOnlyList<GeoPoint> ring) =>
        [.. ring.SelectMany(point => new[] { point.Longitude, point.Latitude })];

    internal static GameTime ParseDate(string text) => GameTime.FromDateTime(
        DateTime.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture));

    internal static string FormatDate(GameTime time) =>
        time.ToDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
