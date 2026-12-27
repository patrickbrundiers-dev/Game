using WorldDominion.Application.Map;
using WorldDominion.Contracts;

namespace WorldDominion.Application.Tests;

public class BorderGlowTests
{
    private const int Width = 7200;
    private static readonly WorldData World = TestWorld.Create();
    private static readonly BorderGlow Glow = new(World.Geometries, Width, -4, 7);

    [Fact]
    public void The_glow_is_strong_at_borders_and_fades_away_from_them()
    {
        // a and b belong to one country, c to another, d to a third.
        var glow = Glow.Calculate([0, 0, 1, 2]);

        Assert.True(At(glow, 0.02, 1.8) > 240, "coast in the west of a");
        Assert.True(At(glow, 1.02, 0.75) > 240, "border between a and c");
        Assert.True(At(glow, 3.0, 1.0) < 50, "middle of b");
        Assert.True(At(glow, 1.5, 0.75) < At(glow, 1.2, 0.75));
        Assert.Equal(0, At(glow, 100, 1));
    }

    [Fact]
    public void Between_provinces_of_one_country_there_is_no_glow()
    {
        var together = Glow.Calculate([0, 0, 0, 0]);
        var apart = Glow.Calculate([0, 1, 0, 0]);

        Assert.True(At(together, 2, 1) < 60);
        Assert.True(At(apart, 2, 1) > 240);
    }

    [Fact]
    public void A_province_in_a_hole_of_another_is_not_covered_by_it()
    {
        // The order of the provinces must not matter.
        var reversed = new BorderGlow([.. World.Geometries.Reverse()], Width, -4, 7);

        Assert.Equal(Glow.Calculate([0, 0, 1, 2]), reversed.Calculate([2, 1, 0, 0]));
    }

    [Fact]
    public void Distances_are_the_same_in_every_direction()
    {
        // At this distance the glow changes by up to 28 from one cell to the next, and a border lies in one of its two cells.
        const double OneCell = 30;

        // The square b is 2 degrees wide and high. Seen from its middle, all sides look the same.
        var glow = Glow.Calculate([0, 1, 1, 2]);

        Assert.Equal(At(glow, 2.4, 1), At(glow, 3.6, 1), OneCell);
        Assert.Equal(At(glow, 3, 0.4), At(glow, 3, 1.6), OneCell);
        Assert.Equal(At(glow, 2.4, 1), At(glow, 3, 0.4), OneCell);
    }

    [Fact]
    public void Owners_can_be_calculated_at_the_same_time()
    {
        var expected = Glow.Calculate([0, 1, 1, 2]);
        var results = new byte[4][];

        Parallel.For(0, results.Length, i => results[i] = Glow.Calculate([0, 1, 1, 2]));

        Assert.All(results, result => Assert.Equal(expected, result));
    }

    private static double At(byte[] glow, double x, double northwards)
    {
        var scale = Width / 360.0;
        return glow[((int)((4 - northwards) * scale) * Glow.Width) + (int)((x + 180) * scale)];
    }
}
