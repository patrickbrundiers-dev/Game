using BenchmarkDotNet.Attributes;
using WorldDominion.Application.Map;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Scenarios;

namespace WorldDominion.Benchmarks;

/// <summary>Map operations on the shipped world and on an artificial world with 12,960 provinces.</summary>
[MemoryDiagnoser]
public class MapBenchmarks
{
    private const int Lookups = 1000;

    private ProvinceGeometry[] _geometries = [];
    private Dictionary<ProvinceId, CountryId> _owners = [];
    private ProvinceLocator _locator = null!;
    private GeoPoint[] _points = [];

    /// <summary>Which world to measure.</summary>
    [Params("1936", "Grid")]
    public string World { get; set; } = string.Empty;

    [GlobalSetup]
    public void Setup()
    {
        if (World == "1936")
        {
            using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "world-1936.json"));
            var world = WorldDataFile.Read(stream);
            _geometries = [.. world.Geometries];
            _owners = world.Ownerships.ToDictionary(entry => entry.Province, entry => entry.Country);
        }
        else
        {
            _geometries = [.. CreateGrid()];
            _owners = _geometries.Select((geometry, i) => (geometry.Province, Owner: new CountryId($"country.c{i / 100}")))
                .ToDictionary(pair => pair.Province, pair => pair.Owner);
        }

        _locator = new ProvinceLocator(_geometries);
        var random = new Random(1936);
        _points = [.. Enumerable.Range(0, Lookups).Select(_ => new GeoPoint(
            random.Next(-180, 180) * GeoPoint.UnitsPerDegree, random.Next(-60, 84) * GeoPoint.UnitsPerDegree))];
    }

    [Benchmark(OperationsPerInvoke = Lookups)]
    public int FindProvince()
    {
        var found = 0;
        foreach (var point in _points)
        {
            found += _locator.Find(point) is null ? 0 : 1;
        }

        return found;
    }

    [Benchmark]
    public object BuildIndex() => new ProvinceLocator(_geometries);

    [Benchmark]
    public object BuildBorders() => BorderBuilder.Build(_geometries, id => _owners[id]);

    private static IEnumerable<ProvinceGeometry> CreateGrid()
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
}
