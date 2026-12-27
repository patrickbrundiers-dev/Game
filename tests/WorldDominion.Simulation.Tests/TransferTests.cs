using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>Provinces that the scenario hands over on a certain day.</summary>
public class TransferTests
{
    private const int Day = 24;

    [Fact]
    public void A_planned_transfer_happens_on_its_day()
    {
        var game = new GameSimulation(Plan("RGGB", 1, Red, 5), Red);

        Run(game, 5 * Day);
        Assert.Equal(Green, game.World.GetOwner(Province(1)));
        Run(game, 1);

        Assert.Equal((Red, Red), (game.World.GetOwner(Province(1)), game.World.GetController(Province(1))));
        Assert.Equal(Green, game.World.GetOwner(Province(2)));
        var transfer = Assert.Single(game.TakeEvents().OfType<ProvinceTransferred>());
        Assert.Equal((Province(1), Green, Red), (transfer.Province, transfer.From, transfer.To));
        Assert.Equal(5 * Day, transfer.Time.HoursSinceStart - 1);
    }

    [Fact]
    public void Troops_leave_the_province_and_a_country_without_provinces_is_gone()
    {
        var data = Plan("RRGGB", 2, Red, 5, (Foot, 2)) with { Treaties = [Treaty(Green, Blue)] };
        var game = new GameSimulation(data with { Ownerships = [.. data.Ownerships, new(Province(3), Red, new(10 * Day))] }, Red);

        Run(game, 6 * Day);
        Assert.Equal(Province(3), Assert.Single(game.Divisions).Location);
        Run(game, 5 * Day);

        Assert.Empty(game.Divisions);
        Assert.Empty(game.GetCountry(Blue).Treaties);
        Assert.Equal(CommandResult.InvalidCountry, game.Execute(new DeclareWar(Red, Green)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void War_and_conquest_cancel_the_plan(bool isConquered)
    {
        var data = Plan("RGGB", 1, Red, 5);
        var start = new GameSimulation(data, Red).CreateSnapshot();
        var game = new GameSimulation(data, start with
        {
            Owners = [.. start.Owners.Select(owner =>
                isConquered && owner.Province == Province(1) ? new ProvinceOwner(Province(1), Blue) : owner)],
            Wars = isConquered ? [] : [new(Green, Red, GameTime.Start)],
        });

        Run(game, 6 * Day);

        Assert.Equal(isConquered ? Blue : Green, game.World.GetOwner(Province(1)));
        Assert.Empty(game.TakeEvents().OfType<ProvinceTransferred>());
    }

    [Fact]
    public void A_saved_game_still_carries_out_the_plan()
    {
        var data = Plan("RGGB", 1, Red, 5);
        var original = new GameSimulation(data, Blue);
        Run(original, 5 * Day);
        var loaded = new GameSimulation(data, original.CreateSnapshot());

        Run(original, Day);
        Run(loaded, Day);

        Assert.Equal(Red, loaded.World.GetOwner(Province(1)));
        Assert.Equivalent(original.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);
    }

    private static void Run(GameSimulation game, int hours) => game.Advance(hours, TestContext.Current.CancellationToken);

    private static WorldData Plan(string map, int province, CountryId to, int day, params (UnitTypeId, int)[] divisions)
    {
        var data = Create(map, divisions);
        return data with { Ownerships = [.. data.Ownerships, new(Province(province), to, new(day * Day))] };
    }

    private static TreatyDefinition Treaty(CountryId first, CountryId second) =>
        new(TreatyKind.Alliance, first, second, GameTime.Start, null);
}
