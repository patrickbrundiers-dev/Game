using System.Text;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Scenarios;

namespace WorldDominion.Infrastructure.Tests;

public class WorldDataFileTests
{
    [Fact]
    public void Written_scenarios_read_back_unchanged()
    {
        var bytes = Write(TestWorld.Create());

        var world = WorldDataFile.Read(new MemoryStream(bytes));

        Assert.Equivalent(TestWorld.Create(), world, strict: true);
        Assert.Equal(bytes, Write(world));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("not json")]
    public void Damaged_files_are_reported(string text) =>
        Assert.Throws<WorldDataException>(() => WorldDataFile.Read(new MemoryStream(Encoding.UTF8.GetBytes(text))));

    [Theory]
    [InlineData("\"formatVersion\":4", "\"formatVersion\":3")]
    [InlineData("\"kind\":\"guarantee\"", "\"kind\":\"friendship\"")]
    [InlineData("#ff0000", "red")]
    [InlineData("\"symbol\":\"armor\"", "\"symbol\":\"dragon\"")]
    [InlineData("\"id\":\"province.a\"", "\"id\":\"A\"")]
    [InlineData("\"from\":\"1936-01-01\"", "\"from\":\"1.1.1936\"")]
    [InlineData("\"polygons\":[[[", "\"polygons\":[[[1,")]
    public void Wrong_values_are_reported(string original, string replacement)
    {
        var text = Encoding.UTF8.GetString(Write(TestWorld.Create()));
        Assert.Contains(original, text, StringComparison.Ordinal);

        var changed = text.Replace(original, replacement, StringComparison.Ordinal);

        Assert.Throws<WorldDataException>(() => WorldDataFile.Read(new MemoryStream(Encoding.UTF8.GetBytes(changed))));
    }

    [Fact]
    public void Contradictions_are_reported_together()
    {
        var world = TestWorld.Create();
        var broken = world with
        {
            Countries = [world.Countries[0] with { CapitalProvince = TestWorld.A, Ai = new(101, GameTime.Start) }],
            Provinces = [.. world.Provinces, world.Provinces[0], new(new("province.x"), "X", 1, -1)],
            Geometries = [.. world.Geometries.Skip(1), new(new("province.y"), [])],
            Treaties =
            [
                new(TreatyKind.Alliance, TestWorld.Blue, TestWorld.Blue, new(48), new(24)),
                new(TreatyKind.Guarantee, TestWorld.Blue, new("country.z"), GameTime.Start, null),
                new(TreatyKind.Guarantee, TestWorld.Blue, new("country.z"), GameTime.Start, null),
            ],
        };

        var message = Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(broken)).Message;

        Assert.Contains("belongs to unknown country country.red", message, StringComparison.Ordinal);
        Assert.Contains("capital province province.a does not belong to country.blue", message, StringComparison.Ordinal);
        Assert.Contains("aggression of country.blue is not between", message, StringComparison.Ordinal);
        Assert.Contains("needs two different known countries", message, StringComparison.Ordinal);
        Assert.Contains("ends before it begins", message, StringComparison.Ordinal);
        Assert.Contains("exists twice", message, StringComparison.Ordinal);
        Assert.Contains("Duplicate province province.a", message, StringComparison.Ordinal);
        Assert.Contains("province.x has no owner at the start", message, StringComparison.Ordinal);
        Assert.Contains("province.x has negative industry", message, StringComparison.Ordinal);
        Assert.Contains("province.a has no geometry", message, StringComparison.Ordinal);
        Assert.Contains("Geometry for unknown province province.y", message, StringComparison.Ordinal);
        Assert.Contains("province.y has an empty or degenerate shape", message, StringComparison.Ordinal);
    }

    private static byte[] Write(WorldData world)
    {
        using var stream = new MemoryStream();
        WorldDataFile.Write(stream, world);
        return stream.ToArray();
    }
}
