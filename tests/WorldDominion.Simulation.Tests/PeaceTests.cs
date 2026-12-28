using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>What conquerors do with the provinces of a country that gave up, and what the loser owes.</summary>
public class PeaceTests
{
    private const int Day = 24;
    private const int Year = 365 * Day;

    [Fact]
    public void The_player_decides_about_a_defeated_country()
    {
        var game = Defeat("RRBBBG", Red);

        var conference = Assert.Single(game.ConferencesOfPlayer);
        Assert.Equal((Blue, Red), (conference.Loser, conference.Victor));
        Assert.Equal([Province(2), Province(3), Province(4)], conference.Provinces);
        Assert.Contains(game.TakeEvents(), happened => happened is ConferenceOpened { Loser.Value: "country.b", Victor.Value: "country.r" });
        Assert.All(conference.Provinces, province => Assert.Equal(Red, game.World.GetOwner(province)));

        // Time passes until the decision, and without one everything stays with the conqueror.
        Run(game, 13 * Day);
        Assert.Single(game.ConferencesOfPlayer);
        Run(game, 2 * Day);
        Assert.Empty(game.ConferencesOfPlayer);
        Assert.Contains(game.TakeEvents(), happened => happened is PeaceSettled { IsLoserAlive: false, GivenAway: 0 });
        Assert.All(conference.Provinces, province => Assert.Equal(Red, game.World.GetOwner(province)));
    }

    [Fact]
    public void A_loser_that_gets_its_capital_back_lives_on_with_duties()
    {
        var game = Defeat("RRBBBG", Red);

        Assert.Equal(CommandResult.Accepted, game.Execute(Peace([new(Province(2), Blue), new(Province(3), Blue)], 30, true)));

        Assert.Equal([Blue, Blue, Red], Enumerable.Range(2, 3).Select(i => game.World.GetOwner(Province(i))));
        Assert.Contains(game.TakeEvents(), happened => happened is PeaceSettled { IsLoserAlive: true, GivenAway: 2, ReparationPercent: 30, IsDisarmed: true });
        var duty = Assert.Single(game.GetCountry(Blue).Duties);
        Assert.Equal((Blue, Red, 30, true), (duty.Country, duty.To, duty.Percent, duty.IsDisarmed));
        Assert.Equal([duty], game.GetCountry(Red).Duties);
        Assert.Contains(game.Divisions, division => division.Owner == Blue);
        Assert.All(game.Divisions.Where(division => division.Owner == Red), division =>
            Assert.Equal(Red, game.World.GetController(division.Location.Province!.Value)));
        Assert.Equal(CommandResult.TreatyInForce, game.Execute(new DeclareWar(Red, Blue)));
        Assert.Equal(CommandResult.NoSuchConference, game.Execute(Peace([], 0, false)));
    }

    [Fact]
    public void Provinces_go_only_to_those_who_have_to_do_with_the_war()
    {
        // Green fights against Blue as well. Yellow only watches.
        var game = Defeat("RRBBBGY", Red, green: true);
        var conference = Assert.Single(game.ConferencesOfPlayer);

        Assert.Equal([Green], conference.Partners);
        Assert.Equal([Blue, Green], game.GetRecipients(conference));
        Assert.Equal(CommandResult.InvalidCountry, game.Execute(Peace([new(Province(4), Country('Y'))], 0, false)));
        Assert.Equal(CommandResult.InvalidCountry, game.Execute(Peace([new(Province(4), Red)], 0, false)));
        Assert.Equal(CommandResult.NotYourProvince, game.Execute(Peace([new(Province(1), Green)], 0, false)));
        Assert.Equal(CommandResult.UnknownProvince, game.Execute(Peace([new(Province(99), Green)], 0, false)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(Peace([new(Province(4), Green), new(Province(4), Blue)], 0, false)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(Peace([], PeaceTerms.MostPercent + 1, false)));
        Assert.Equal(CommandResult.CapitalNeeded, game.CheckPeace(Peace([new(Province(4), Blue)], 0, false)));
        Assert.Single(game.ConferencesOfPlayer);

        Assert.Equal(CommandResult.Accepted, game.Execute(Peace([new(Province(4), Green)], 50, true)));
        Assert.Equal((Green, Red), (game.World.GetOwner(Province(4)), game.World.GetOwner(Province(2))));

        // A country that no longer exists owes nothing.
        Assert.Empty(game.GetCountry(Red).Duties);
    }

    [Fact]
    public void Countries_that_the_loser_had_conquered_can_be_liberated()
    {
        var game = Defeat("RRGGBB", Red, change: owners => [.. owners.Select(owner =>
            owner.Country == Green ? new ProvinceOwner(owner.Province, Blue, Red) : owner)]);
        Assert.Equal(CommandResult.CapitalNeeded, game.CheckPeace(Peace([new(Province(3), Green)], 0, false)));

        Assert.Equal(CommandResult.Accepted, game.Execute(Peace([new(Province(2), Green), new(Province(3), Green)], 0, false)));

        Assert.Equal((Green, Green, Red), (game.World.GetOwner(Province(2)), game.World.GetOwner(Province(3)), game.World.GetOwner(Province(4))));
        Assert.Contains(new CountryLiberated(game.CurrentTime, Green, Red), game.TakeEvents());
        Assert.Contains(game.GetRelation(Green, Red).Reasons, reason => reason.Kind == RelationReasonKind.Helped);
    }

    [Fact]
    public void Losers_pay_a_share_of_their_taxes_until_the_time_is_over()
    {
        var game = Defeat("RRBBBG", Red, industry: _ => 4);
        game.Execute(Peace([new(Province(2), Blue), new(Province(3), Blue)], 40, false));

        Run(game, 2 * Day);

        var (loser, victor) = (game.GetCountry(Blue).Economy.Budget, game.GetCountry(Red).Economy.Budget);
        Assert.True(loser.Taxes > 0);
        Assert.Equal(-loser.Taxes * 40 / 100, loser.Reparations);
        Assert.Equal(-loser.Reparations, victor.Reparations);

        var snapshot = game.CreateSnapshot();
        var later = new GameSimulation(Data("RRBBBG", _ => 4), snapshot with { Time = new GameTime(snapshot.Time.HoursSinceStart + (10 * Year)) });
        Run(later, Day);
        Assert.Contains(later.TakeEvents(), happened => happened is PeaceDutyEnded);
        Assert.Empty(later.GetCountry(Blue).Duties);
    }

    [Fact]
    public void A_disarmed_country_may_have_only_a_small_army_without_ships_and_aircraft()
    {
        var game = Defeat("RRBBBG", Red, industry: _ => 4);
        game.Execute(Peace([new(Province(2), Blue), new(Province(3), Blue)], 0, true));
        Assert.Single(game.Divisions, division => division.Owner == Blue);

        Assert.Equal(CommandResult.Disarmed, game.Execute(new ProduceDivision(Blue, Fighter)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new ProduceDivision(Blue, Foot)));
        Assert.Equal(CommandResult.Disarmed, game.Execute(new ProduceDivision(Blue, Foot)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new ProduceDivision(Red, Fighter)));
        Assert.Equal(2, game.GetArmyLimit(Blue));
        Assert.Null(game.GetArmyLimit(Red));

        // It cannot begin a war either, but others can attack it.
        Assert.Equal(CommandResult.Disarmed, game.Execute(new DeclareWar(Blue, Green)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new DeclareWar(Green, Blue)));
    }

    [Fact]
    public void A_new_war_between_the_two_ends_the_duties()
    {
        var game = Defeat("RRBBBG", Red);
        game.Execute(Peace([new(Province(2), Blue)], 40, true));
        game.Execute(new CancelTreaty(Red, Blue, TreatyKind.NonAggression));
        Run(game, 91 * Day);
        Assert.Single(game.GetCountry(Blue).Duties);

        Assert.Equal(CommandResult.Accepted, game.Execute(new DeclareWar(Red, Blue)));

        Assert.Empty(game.GetCountry(Blue).Duties);
        Assert.Equal(CommandResult.Accepted, game.Execute(new ProduceDivision(Blue, Fighter)));
    }

    [Fact]
    public void Peaceful_countries_give_everything_back_and_ask_for_reparations()
    {
        // Blue owns the homeland of Green. Red is led by the computer.
        var game = Defeat("RRGGBBY", Country('Y'), change: owners => [.. owners.Select(owner =>
            owner.Country == Green ? new ProvinceOwner(owner.Province, Blue, Red) : owner)]);

        Assert.Equal([Red, Red, Green, Green, Blue, Blue], Enumerable.Range(0, 6).Select(i => game.World.GetOwner(Province(i))));
        var duty = Assert.Single(game.GetCountry(Blue).Duties);
        Assert.Equal((20, true), (duty.Percent, duty.IsDisarmed));
        Assert.Empty(game.CreateSnapshot().Conferences);
    }

    [Fact]
    public void Whoever_wanted_the_land_keeps_it()
    {
        var conqueror = Defeat("RRBBBY", Country('Y'), ai: new AiProfile(50, new GameTime(100 * Year)));
        Assert.All(Enumerable.Range(0, 5), i => Assert.Equal(Red, conqueror.World.GetOwner(Province(i))));
        Assert.Contains(conqueror.TakeEvents(), happened => happened is PeaceSettled { IsLoserAlive: false });
    }

    [Fact]
    public void A_saved_conference_goes_on()
    {
        var game = Defeat("RRBBBGY", Red, green: true);
        var loaded = new GameSimulation(Data("RRBBBGY"), game.CreateSnapshot());
        Assert.Equivalent(game.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);

        Assert.Equal(CommandResult.Accepted, loaded.Execute(Peace([new(Province(2), Blue)], 10, true)));
        var again = new GameSimulation(Data("RRBBBGY"), loaded.CreateSnapshot());
        Run(loaded, 5 * Day);
        Run(again, 5 * Day);
        Assert.Equivalent(loaded.CreateSnapshot(), again.CreateSnapshot(), strict: true);

        var broken = game.CreateSnapshot();
        Assert.Throws<ArgumentException>(() => new GameSimulation(
            Data("RRBBBGY"), broken with { Duties = [new(Red, Red, 10, false, new GameTime(Year))] }));
        Assert.Throws<ArgumentException>(() => new GameSimulation(
            Data("RRBBBGY"), broken with { Conferences = [.. broken.Conferences, .. broken.Conferences] }));
    }

    [Fact]
    public void Countries_can_be_compared()
    {
        var game = new GameSimulation(
            Create("RRB", [(Foot, 0), (Tank, 1), (Foot, 2)], i => i).WithWings((Fighter, 2)), Red);
        game.Execute(new DeclareWar(Red, Blue));

        var countries = game.CompareCountries();

        Assert.Equal([Blue, Red], countries.Select(country => country.Country));
        Assert.Equal((1, 2, 1, 1, 0, 1), (
            countries[0].Provinces, countries[0].Industry, countries[0].Divisions, countries[0].Wings, countries[0].Squadrons, countries[0].Enemies));
        Assert.Equal((2, 1, 2, 0), (countries[1].Provinces, countries[1].Industry, countries[1].Divisions, countries[1].Wings));
        Assert.True(countries[1].Power > countries[0].Power);
        Assert.Equal(game.GetCountry(Red).Economy.Population, countries[1].Population);
    }

    private static SettlePeace Peace(ProvinceAward[] awards, int percent, bool disarm) => new(Red, Blue, awards, percent, disarm);

    private static WorldData Data(string map, Func<int, int>? industry = null, AiProfile? ai = null) =>
        Create(map, [(Tank, 1), (Tank, 1)], industry, ai).WithWings();

    /// <summary>Red already holds all provinces of Blue except for the last one and takes that one as well.</summary>
    private static GameSimulation Defeat(
        string map,
        CountryId player,
        bool green = false,
        Func<int, int>? industry = null,
        AiProfile? ai = null,
        Func<IReadOnlyList<ProvinceOwner>, IReadOnlyList<ProvinceOwner>>? change = null)
    {
        var data = Data(map, industry, ai);
        var start = new GameSimulation(data, player).CreateSnapshot();
        var last = Province(map.LastIndexOf('B'));
        IReadOnlyList<ProvinceOwner> owners =
            [.. start.Owners.Select(owner => owner.Country == Blue && owner.Province != last ? owner with { Controller = Red } : owner)];
        var game = new GameSimulation(data, start with
        {
            Owners = change?.Invoke(owners) ?? owners,
            Wars = green ? [new(Blue, Green, GameTime.Start), new(Blue, Red, GameTime.Start)] : [new(Blue, Red, GameTime.Start)],
            Divisions = [.. start.Divisions.Select(division => division with { Location = Province(map.LastIndexOf('B') - 1) })],
        });
        game.Execute(new MoveDivision(Red, new(1), last));
        for (var hour = 0; hour < 10 * Day && game.CreateSnapshot().Wars.Any(war => war.Second == Red); hour++)
        {
            game.Advance(1);
        }

        Assert.False(game.IsAtWar(Red, Blue));
        return game;
    }

    private static void Run(GameSimulation game, int hours) => game.Advance(hours);
}
