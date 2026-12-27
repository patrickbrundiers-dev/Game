using WorldDominion.Contracts;

namespace WorldDominion.Benchmarks;

/// <summary>An artificial world of 180 x 72 equal provinces with 40 points each.</summary>
internal static class GridWorld
{
    public static IEnumerable<ProvinceGeometry> CreateGeometries()
    {
        const int Size = 2 * GeoPoint.UnitsPerDegree;
        const int PointsPerSide = 10;
        for (var x = 0; x < 180; x++)
        {
            for (var y = 0; y < 72; y++)
            {
                var (west, south) = ((x * Size) - (180 * GeoPoint.UnitsPerDegree), (y * Size) - (60 * GeoPoint.UnitsPerDegree));
                var steps = Enumerable.Range(0, PointsPerSide).Select(i => i * Size / PointsPerSide).ToArray();
                GeoPoint[] ring =
                [
                    .. steps.Select(step => new GeoPoint(west + step, south)),
                    .. steps.Select(step => new GeoPoint(west + Size, south + step)),
                    .. steps.Select(step => new GeoPoint(west + Size - step, south + Size)),
                    .. steps.Select(step => new GeoPoint(west, south + Size - step)),
                ];
                yield return new ProvinceGeometry(new ProvinceId($"province.x{x}-y{y}"), [new MapPolygon(ring, [])]);
            }
        }
    }

    /// <summary>The whole grid belongs to one country with the given number of infantry divisions.</summary>
    public static WorldData CreateWorld(int divisions)
    {
        var country = new CountryId("country.grid");
        var type = new UnitTypeId("unit.infantry");
        ProvinceGeometry[] geometries = [.. CreateGeometries().OrderBy(geometry => geometry.Province)];
        return new WorldData(
            "scenario.grid",
            "Grid",
            GameTime.Start,
            [new(country, "Grid", "Grid", "None", new CapitalDefinition("Centre", 1, 1), 0, true, geometries[0].Province, new AiProfile(0, GameTime.Start), new ResearchProfile(0, []))],
            [.. geometries.Select(geometry => new ProvinceDefinition(geometry.Province, geometry.Province.Value, 1, 1, 1000, []))],
            [.. geometries.Select(geometry => new ProvinceOwnership(geometry.Province, country, GameTime.Start))],
            geometries,
            [],
            [],
            [],
            new FactoryDefinition(1000, []),
            [],
            [new(type, "Infantry", UnitSymbol.Infantry, 30, 12, 20, 900, "Infantry", "Inf.", 15000, [], [])],
            [.. Enumerable.Range(1, divisions).Select(i => new DivisionDefinition(
                new(i), $"{i}", $"{i}", type, country, geometries[i * 6 % geometries.Length].Province))],
            [],
            [],
            [],
            []);
    }
}
