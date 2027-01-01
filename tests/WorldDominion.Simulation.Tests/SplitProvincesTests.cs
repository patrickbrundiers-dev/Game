using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>Saved games from a time when several provinces were still a single one.</summary>
public class SplitProvincesTests
{
    private const int Day = 24;

    private static readonly ProvinceId Old = new("province.old");

    /// <summary>Red has three provinces that were one, Blue lies next to them and has a harbour at the same sea.</summary>
    private static readonly WorldData Scenario = CreateScenario();

    [Fact]
    public void Everything_in_a_split_province_is_shared_out()
    {
        var game = Load(saved => saved with
        {
            Factories = [new(Old, 13)],
            Populations = [new(Old, 1000), new(Province(3), 7)],
            Damage = [new(Old, 300)],
            Nuclear = new([], [new(Old, 50)], 0),
            Economies = [.. saved.Economies.Select(economy => economy.Country == Red ? economy with { Construction = [new(Old, 5)] } : economy)],
        });

        var now = game.CreateSnapshot();
        Assert.Equal([Red, Red, Red, Blue], now.Owners.Select(entry => entry.Country));
        Assert.Equal([2, 9, 2], [.. Enumerable.Range(0, 3).Select(i => game.GetProvince(Province(i)).Industry)]);
        Assert.Equal([250, 500, 250, 7], now.Populations.Select(entry => entry.Count));
        Assert.Equal([300, 300, 300], now.Damage.Select(entry => entry.Permille));
        Assert.Equal(3, now.Nuclear!.Fallout.Count);
        Assert.Equal(Province(1), now.Economies.Single(economy => economy.Country == Red).Construction.Single().Province);
    }

    [Fact]
    public void Troops_find_their_place_in_the_new_provinces()
    {
        var sea = new PlaceId(Sea(0));
        var old = new PlaceId(Old);
        var game = Load(saved => saved with
        {
            Divisions =
            [
                saved.Divisions[0] with { Location = old, Path = [], StageHoursLeft = 0 },
                saved.Divisions[1] with { Location = old, Path = [new(Province(3))], StageHoursLeft = 20, IsRetreating = true },
                saved.Divisions[2] with { Location = sea, Path = [old, new(Province(3))], StageHoursLeft = 30 },
                saved.Divisions[3] with { Location = new(Province(3)), Path = [old], StageHoursLeft = 10 },
            ],
        });

        var divisions = game.Divisions.OrderBy(division => division.Id).ToArray();
        Assert.Equal([new(Province(1)), new(Province(0)), sea, new(Province(3))], divisions.Select(division => division.Location));
        Assert.Equal([new PlaceId(Province(2))], divisions[2].Path);
        Assert.All(divisions.Where((_, i) => i != 2), division => Assert.Empty(division.Path));
        game.Advance(10 * Day, TestContext.Current.CancellationToken);
        Assert.Equal(new(Province(2)), game.Divisions.Single(division => division.Id == divisions[2].Id).Location);
    }

    [Fact]
    public void A_newer_game_stays_as_it_is()
    {
        var saved = new GameSimulation(Scenario, Red).CreateSnapshot();

        Assert.Equal(saved.Owners, new GameSimulation(Scenario, saved).CreateSnapshot().Owners);
        Assert.Throws<ArgumentException>(() => new GameSimulation(Scenario, saved with { Factories = [new(Old, 3)] }));
    }

    private static WorldData CreateScenario()
    {
        var world = Create("RRRB", [(Foot, 0), (Foot, 0), (Foot, 0), (Foot, 0)], i => i == 1 ? 4 : i == 3 ? 0 : 1).WithSeas([[2, 3]]);
        return world with
        {
            Provinces = [.. world.Provinces.Select((province, i) => i == 3 ? province : province with { Formerly = Old, Population = i == 1 ? 200 : 100 })],
        };
    }

    private static GameSimulation Load(Func<GameSnapshot, GameSnapshot> change)
    {
        var start = new GameSimulation(Scenario, Red).CreateSnapshot();
        return new(Scenario, change(start with
        {
            Owners = [new(Old, Red), new(Province(3), Blue)],
            Populations = [],
            Divisions = [.. start.Divisions.Select(division => division with { Location = new(Old) })],
        }));
    }
}
