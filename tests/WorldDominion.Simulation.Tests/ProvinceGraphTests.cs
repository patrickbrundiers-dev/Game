using WorldDominion.Contracts;
using WorldDominion.Simulation;

namespace WorldDominion.Simulation.Tests;

public class ProvinceGraphTests
{
    // Numbers follow the order of the IDs: a = 0, b = 1, c = 2, d = 3.
    private readonly ProvinceGraph _graph = new(TestWorld.Create().Geometries);

    [Fact]
    public void Provinces_with_a_common_border_are_neighbours_in_both_directions()
    {
        Assert.Equal([1, 2], _graph.GetNeighbours(0).Select(link => link.Province));
        Assert.Equal([0], _graph.GetNeighbours(1).Select(link => link.Province));
        Assert.Equal([0], _graph.GetNeighbours(2).Select(link => link.Province));
        Assert.Empty(_graph.GetNeighbours(3));
    }

    [Fact]
    public void Distance_is_measured_between_the_centres()
    {
        // From 1° E to 3° E at 1° N: 2° * 111.195 km * cos 1° = 222.4 km.
        Assert.Equal(222, _graph.GetDistance(0, 1));
        Assert.Equal(_graph.GetDistance(0, 1), _graph.GetDistance(1, 0));
        Assert.Throws<ArgumentException>(() => _graph.GetDistance(0, 3));
    }

    [Theory]
    [InlineData(60, 111.195)]
    [InlineData(80, 38.617)]
    public void Distances_shrink_towards_the_poles(int latitude, double expected)
    {
        var graph = new ProvinceGraph(
        [
            Box("province.a", 0, (latitude * 10_000) - 10_000),
            Box("province.b", 20_000, (latitude * 10_000) - 10_000),
        ]);

        Assert.InRange(graph.GetDistance(0, 1), expected - 1, expected + 1);
    }

    [Fact]
    public void Neighbours_across_the_date_line_are_close()
    {
        var graph = new ProvinceGraph(
        [
            new(new("province.a"), [new(TestWorld.Square(1_780_000, 0, 20_000), []), new(TestWorld.Square(-1_800_000, 0, 10_000), [])]),
            Box("province.b", -1_790_000, 0, 10_000),
        ]);

        Assert.InRange(graph.GetDistance(0, 1), 200, 300);
    }

    [Fact]
    public void Path_avoids_closed_provinces_and_ends_at_the_target()
    {
        Assert.Equal([0, 2], _graph.FindPath(1, 2, _ => true));
        Assert.Null(_graph.FindPath(1, 2, province => province != 0));
        Assert.Null(_graph.FindPath(0, 3, _ => true));
        Assert.Empty(_graph.FindPath(0, 0, _ => true)!);
    }

    [Fact]
    public void Path_goes_around_obstacles_and_is_always_the_same()
    {
        // A 1° grid of 9 x 9 boxes, numbered row by row.
        var boxes = Enumerable.Range(0, 81).Select(i => Box($"province.x{i:d2}", i % 9 * 10_000, i / 9 * 10_000, 10_000)).ToArray();
        var graph = new ProvinceGraph(boxes);

        var path = graph.FindPath(0, 80, _ => true)!;

        Assert.Equal(16, path.Count);
        Assert.Equal(path, new ProvinceGraph(boxes).FindPath(0, 80, _ => true));

        // A wall in column 4 down to row 4 forces a detour through row 5: 5 down, 8 across, 1 up.
        Assert.Equal(14, graph.FindPath(0, 44, province => province is not (4 or 13 or 22 or 31 or 40))!.Count);
    }

    private static ProvinceGeometry Box(string id, int west, int south, int size = 20_000) =>
        new(new(id), [new(TestWorld.Square(west, south, size), [])]);
}
