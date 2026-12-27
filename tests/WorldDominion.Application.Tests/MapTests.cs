using WorldDominion.Application.Map;
using WorldDominion.Contracts;

namespace WorldDominion.Application.Tests;

public class MapTests
{
    private static readonly WorldData World = TestWorld.Create();

    [Theory]
    [InlineData(2_000, 2_000, "province.a")]
    [InlineData(30_000, 10_000, "province.b")]
    [InlineData(7_000, 7_000, "province.c")] // Inside the hole of a.
    [InlineData(-1_799_999, -40_000, "province.d")]
    [InlineData(1_000_000, 0, null)]
    [InlineData(1_800_000, 900_000, null)]
    [InlineData(9_000_000, 0, null)]
    public void Locator_finds_the_province_at_a_point(int longitude, int latitude, string? expected) =>
        Assert.Equal(expected, new ProvinceLocator(World.Geometries).Find(new GeoPoint(longitude, latitude))?.Value);

    [Fact]
    public void Points_on_a_shared_border_belong_to_exactly_one_side()
    {
        var a = new ProvinceLocator([World.Geometries[0]]);
        var b = new ProvinceLocator([World.Geometries[1]]);

        for (var latitude = 1; latitude < 20_000; latitude += 777)
        {
            var point = new GeoPoint(20_000, latitude);
            Assert.True(a.Find(point) is null != b.Find(point) is null);
        }
    }

    [Fact]
    public void Locator_agrees_with_a_search_without_index()
    {
        // Many random triangles; the first hit by order must match for every point.
        var random = new Random(1936);
        GeoPoint Next(int west, int south) => new(west + random.Next(80_000), south + random.Next(80_000));
        var geometries = Enumerable.Range(0, 300).Select(i =>
        {
            var (west, south) = (random.Next(-1_800_000, 1_700_000), random.Next(-900_000, 800_000));
            return new ProvinceGeometry(
                new ProvinceId($"province.{i}"),
                [new MapPolygon([Next(west, south), Next(west, south), Next(west, south)], [])]);
        }).ToArray();
        var indexed = new ProvinceLocator(geometries);
        var single = geometries.Select(geometry => new ProvinceLocator([geometry])).ToArray();

        foreach (var geometry in geometries)
        {
            var corners = geometry.Polygons[0].Shell;
            var center = new GeoPoint((int)corners.Average(p => p.Longitude), (int)corners.Average(p => p.Latitude));
            Assert.Equal(single.Select(locator => locator.Find(center)).FirstOrDefault(found => found is not null), indexed.Find(center));
        }
    }

    [Fact]
    public void Borders_are_classified_by_their_two_sides()
    {
        var owners = World.Ownerships.ToDictionary(entry => entry.Province, entry => entry.Country);

        var map = new BorderMap(World.Geometries);
        var borders = map.GetAll(id => owners[id]);

        // a and b share one edge and both belong to Red. c shares its four edges with a but belongs to Blue.
        // d has four edges, one of them on the 180th meridian, which is no border.
        Assert.Single(borders, border => border.Kind == BorderKind.Province);
        Assert.Equal(4, borders.Count(border => border.Kind == BorderKind.Country));
        Assert.Equal(3 + 3 + 3, borders.Count(border => border.Kind == BorderKind.Coast));

        Assert.Equal(borders.Where(border => border.Kind == BorderKind.Country), map.GetCountryBorders(id => owners[id]));
        Assert.Empty(map.GetCountryBorders(_ => TestWorld.Red));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(134_000, 525_200)]
    [InlineData(-1_800_000, -600_000)]
    [InlineData(1_800_000, 840_000)]
    public void Projection_is_reversible(int longitude, int latitude)
    {
        var point = new GeoPoint(longitude, latitude);

        var (x, y) = MapProjection.Project(point);

        Assert.Equal(point, MapProjection.Unproject(x, y));
    }

    [Fact]
    public void Projection_puts_north_at_the_top_and_rejects_points_outside()
    {
        Assert.True(MapProjection.Project(0, 60).Y < MapProjection.Project(0, 50).Y);
        Assert.Null(MapProjection.Unproject(181, 0));
        Assert.Null(MapProjection.Unproject(0, 200));
    }

    [Fact]
    public void Name_of_a_country_spans_its_connected_provinces_and_ignores_distant_ones()
    {
        var polygons = World.Geometries.SelectMany(geometry => geometry.Polygons).ToArray();

        var mainland = LabelPlacer.FindMainland(polygons[0], [polygons[1], polygons[3]]);
        var anchor = LabelPlacer.Place(mainland);

        Assert.Equal([polygons[0], polygons[1]], mainland);
        Assert.Equal(2, anchor.X, 6);
        Assert.Equal(4, anchor.Width, 6);
    }

    [Fact]
    public void Capital_inside_another_province_belongs_to_the_mainland()
    {
        var polygons = World.Geometries.SelectMany(geometry => geometry.Polygons).ToArray();

        // Province c lies in a hole of province a, which touches b.
        Assert.Equal(3, LabelPlacer.FindMainland(polygons[2], polygons).Count);
    }

    [Fact]
    public void Name_is_placed_inside_a_bent_area()
    {
        // An L: a narrow column in the west and a wide foot in the south. The centre of its box is outside.
        var bent = new MapPolygon(
            [new(0, 0), new(100_000, 0), new(100_000, 20_000), new(10_000, 20_000), new(10_000, 100_000), new(0, 100_000)], []);

        var anchor = LabelPlacer.Place([bent]);
        var point = MapProjection.Unproject(anchor.X, anchor.Y);

        Assert.InRange(point!.Value.Latitude, 0, 20_000);
        Assert.Equal(10, anchor.Width, 6);
    }

    [Fact]
    public void Name_does_not_cross_a_hole()
    {
        var ring = new MapPolygon(TestWorld.Square(0, 0, 30_000), [TestWorld.Square(1_000, 1_000, 28_000)]);

        Assert.True(LabelPlacer.Place([ring]).Width is > 2.9 or < 0.2);
        Assert.Throws<ArgumentOutOfRangeException>(() => LabelPlacer.Place([]));
    }
}
