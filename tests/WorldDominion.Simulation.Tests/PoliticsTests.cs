using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

public class PoliticsTests
{
    private const int Day = 24;
    private const int Month = 30 * Day;

    private static readonly PartyId Centre = new("party.centre");
    private static readonly PartyId Force = new("party.force");
    private static readonly PartyId Left = new("party.left");

    [Fact]
    public void Countries_begin_with_the_politics_of_the_scenario()
    {
        var game = Start();
        var red = Of(game, Red);
        Assert.Equal((GovernmentForm.Democracy, Centre, 500), (red.State.Form, red.Ruling.Definition.Id, red.State.Satisfaction));
        Assert.Equal([(Centre, 500, "Mitte"), (Left, 400, "Rote Linke"), (Force, 100, "Härte")], red.Parties.Select(party => (party.Definition.Id, party.Permille, party.Name)));
        Assert.Equal(GovernmentForm.Dictatorship, Of(game, Blue).State.Form);

        // Without a list, the usual support counts.
        Assert.Equal([400, 200, 400], Of(game, Blue).State.Support.Select(entry => entry.Permille));
    }

    [Fact]
    public void Without_rules_there_are_no_politics()
    {
        var game = new GameSimulation(CreateWorld(), Red);
        Run(game, 2 * Month);

        Assert.Null(game.GetCountry(Red).Politics);
        Assert.Null(game.CreateSnapshot().Politics);
        Assert.Null(game.CompareCountries()[0].Satisfaction);
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new SetDomesticPolicy(Red, DomesticPolicy.Reforms)));
        Assert.Equal(CommandResult.NoDemocracy, game.Execute(new CallElection(Red)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new ChangeGovernmentForm(Red, GovernmentForm.Dictatorship)));
    }

    [Fact]
    public void Satisfaction_goes_to_what_the_reasons_add_up_to()
    {
        var game = Change(Start(), Red, politics => politics with { Satisfaction = 100, NextElection = Later(3000) });
        var goal = Of(game, Red).Goal;
        Assert.Equal(goal, Of(game, Red).Reasons.Sum(reason => reason.Points));

        Run(game, Month + 1);
        var first = Of(game, Red).State.Satisfaction;
        Assert.InRange(first, 101, goal - 1);
        Run(game, 2 * Month);
        Assert.InRange(Of(game, Red).State.Satisfaction, first + 1, goal);
    }

    [Fact]
    public void Reforms_and_social_spending_please_and_crises_and_the_fallen_do_not()
    {
        var game = Start();
        var before = Of(game, Red).Goal;
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetDomesticPolicy(Red, DomesticPolicy.Reforms)));
        Assert.Equal(before + 100, Of(game, Red).Goal);

        var snapshot = game.CreateSnapshot();
        var worse = new GameSimulation(Scenario(), snapshot with
        {
            Economies = [.. snapshot.Economies.Select(economy => economy with { Spending = new(50, 0, 50_000, 0), Mode = EconomyMode.Rearmament })],
            Politics = [.. snapshot.Politics!.Select(politics => politics with { Weariness = 120 })],
        });
        Assert.Equal(100, PointsOf(worse, SatisfactionReasonKind.Social));
        Assert.Equal(-20, PointsOf(worse, SatisfactionReasonKind.Armament));
        Assert.Equal(-120, PointsOf(worse, SatisfactionReasonKind.Fallen));

        static int PointsOf(GameSimulation game, SatisfactionReasonKind kind) => Of(game, Red).Reasons.Single(reason => reason.Kind == kind).Points;
    }

    [Fact]
    public void Fallen_soldiers_make_people_tired_and_time_heals_it()
    {
        var game = Change(Start(), Red, politics => politics with { NewFallen = 200_000, NextElection = Later(3000) });
        Run(game, Month + 1);
        var tired = Of(game, Red).State;
        Assert.InRange(tired.Weariness, 1, Politics.MostWeariness);
        Assert.Equal(0, tired.NewFallen);

        Run(game, 12 * Month);
        Assert.InRange(Of(game, Red).State.Weariness, 0, tired.Weariness * 2 / 3);
    }

    [Fact]
    public void Satisfaction_changes_the_output()
    {
        var usual = Output(500);
        Assert.Equal((usual, usual), (Output(400), Output(600)));
        Assert.Equal(usual * 80 / 100, Output(0));
        Assert.Equal(usual * 104 / 100, Output(1000));

        static long Output(int satisfaction) =>
            Change(Start(), Red, politics => politics with { Satisfaction = satisfaction }).GetCountry(Red).Economy.DailyOutput;
    }

    [Fact]
    public void An_election_brings_the_strongest_movement_to_power()
    {
        var game = Change(Start(), Red, politics => politics with { Support = Support(250, 50, 700), NextElection = Later(2) });
        Run(game, (2 * Day) + 1);

        var election = Assert.Single(game.TakeEvents().OfType<ElectionHeld>(), election => election.Country == Red);
        Assert.Equal((Left, Centre), (election.Winner, election.Previous));
        var state = Of(game, Red).State;
        Assert.Equal((Left, new DateTime(1933, 2, 3).AddMonths(48).Date), (state.Ruling, state.NextElection!.Value.ToDateTime().Date));
        Assert.Equal(1000, state.Support.Sum(entry => entry.Permille));
        Assert.Contains(game.News, news => news.Kind == NewsKind.NewGovernment && news.First == Red && news.Subject == Left.Value);
    }

    [Fact]
    public void Radicals_need_a_great_share_to_govern()
    {
        var few = Change(Start(), Red, politics => politics with { Support = Support(320, 350, 330), NextElection = Later(1) });
        Run(few, Day + 1);
        Assert.NotEqual(Force, Of(few, Red).State.Ruling);

        var many = Change(Start(), Red, politics => politics with { Support = Support(250, 500, 250), NextElection = Later(1) });
        Run(many, Day + 1);
        Assert.Equal(Force, Of(many, Red).State.Ruling);
    }

    [Fact]
    public void Nobody_votes_during_a_war()
    {
        var game = Change(Start(), Red, politics => politics with { NextElection = Later(2) });
        game.Execute(new DeclareWar(Red, Blue));
        Run(game, (3 * Day) + 1);

        Assert.DoesNotContain(game.TakeEvents(), happened => happened is ElectionHeld);
        Assert.True(Of(game, Red).State.NextElection > Later(30));
        Assert.Equal(CommandResult.NotInWar, game.Execute(new CallElection(Red)));
    }

    [Fact]
    public void An_election_can_be_brought_forward_once_in_a_while()
    {
        var game = Change(Start(), Red, politics => politics with { NextElection = Later(700) });
        Assert.Equal(CommandResult.Accepted, Of(game, Red).CanCallElection);
        Assert.Equal(CommandResult.Accepted, game.Execute(new CallElection(Red)));
        Assert.Equal(Later(60), Of(game, Red).State.NextElection);
        Assert.Equal(CommandResult.ChangedRecently, game.Execute(new CallElection(Red)));

        Run(game, (60 * Day) + 1);
        Assert.Contains(game.TakeEvents(), happened => happened is ElectionHeld { Country.Value: "country.r" });
        Assert.Equal(CommandResult.ChangedRecently, game.Execute(new CallElection(Red)));
        Assert.Equal(CommandResult.NoDemocracy, game.Execute(new CallElection(Blue)));
    }

    [Fact]
    public void Only_a_strong_movement_can_abolish_elections()
    {
        var weak = Change(Start(), Red, politics => politics with { Support = Support(350, 100, 550) });
        Assert.Equal(CommandResult.NoSupport, weak.Execute(new ChangeGovernmentForm(Red, GovernmentForm.Authoritarian)));

        var game = Start();
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new ChangeGovernmentForm(Red, GovernmentForm.Dictatorship)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new ChangeGovernmentForm(Red, GovernmentForm.Monarchy)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new ChangeGovernmentForm(Red, GovernmentForm.Democracy)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new ChangeGovernmentForm(Red, GovernmentForm.Authoritarian)));

        var state = Of(game, Red).State;
        Assert.Equal((GovernmentForm.Authoritarian, null, game.CurrentTime, 380), (state.Form, state.NextElection, state.FormSince, state.Satisfaction));
        Assert.Contains(game.TakeEvents(), happened => happened is GovernmentFormChanged { Form: GovernmentForm.Authoritarian });
        Assert.Equal(CommandResult.ChangedRecently, game.Execute(new ChangeGovernmentForm(Red, GovernmentForm.Democracy)));
    }

    [Fact]
    public void A_dictatorship_can_allow_elections()
    {
        var game = new GameSimulation(Scenario(), Blue);
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetDomesticPolicy(Blue, DomesticPolicy.Repression)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new ChangeGovernmentForm(Blue, GovernmentForm.Democracy)));

        var state = Of(game, Blue).State;
        Assert.Equal((GovernmentForm.Democracy, DomesticPolicy.None, Later(180)), (state.Form, state.Policy, state.NextElection));
        Assert.Equal(CommandResult.NotInDemocracy, game.Execute(new SetDomesticPolicy(Blue, DomesticPolicy.Repression)));
        Assert.Contains(game.News, news => news.Kind == NewsKind.Freedom && news.First == Blue);
    }

    [Fact]
    public void Hardly_anybody_stops_the_fall_of_a_hated_government()
    {
        var game = Change(Start(), Red, politics => politics with { Satisfaction = 0, Weariness = Politics.MostWeariness, NextElection = Later(5000) });
        Assert.InRange(Of(game, Red).CoupChance, 30, 100);

        var months = 0;
        for (; months < 200 && Of(game, Red).State.Form == GovernmentForm.Democracy; months++)
        {
            game = Change(game, Red, politics => politics with { Satisfaction = 0 });
            Run(game, Month);
        }

        // Only the enemies of elections use force against a democracy.
        var state = Of(game, Red).State;
        Assert.Equal((GovernmentForm.Dictatorship, Force), (state.Form, state.Ruling));
        Assert.True(state.Satisfaction >= 400);
        Assert.Contains(game.News, news => news.Kind == NewsKind.Coup && news.First == Red && news.Subject == Force.Value && news.Number == (int)GovernmentForm.Dictatorship);
        Assert.True(game.GetProvince(Province(0)).DamagePercent > 0);
    }

    [Fact]
    public void A_democracy_stands_more_than_a_dictatorship()
    {
        var red = Of(Change(Start(), Red, politics => politics with { Satisfaction = 300 }), Red);
        var blue = Of(Change(Start(), Blue, politics => politics with { Satisfaction = 300 }), Blue);

        Assert.Equal((250, 0), (red.CoupBelow, red.CoupChance));
        Assert.Equal(350, blue.CoupBelow);
        Assert.True(blue.CoupChance > 0);
    }

    [Fact]
    public void A_democracy_wants_somebody_new_after_many_years()
    {
        int SupportAfter(GameTime? since)
        {
            var game = new GameSimulation(Scenario(), Start().CreateSnapshot() with { Time = Later(365 * 12) });
            game = Change(game, Red, politics => politics with { RulingSince = since, NextElection = Later(365 * 14) });
            Run(game, 12 * Month);
            return Of(game, Red).Ruling.Permille;
        }

        Assert.True(SupportAfter(null) < SupportAfter(Later(365 * 12)));
    }

    [Fact]
    public void Repression_makes_a_coup_less_likely()
    {
        var game = Change(Start(), Blue, politics => politics with { Satisfaction = 50 });
        var before = Of(game, Blue).CoupChance;
        game = Change(game, Blue, politics => politics with { Policy = DomesticPolicy.Repression });
        Assert.InRange(Of(game, Blue).CoupChance, 1, before / 2);
        Assert.Equal(0, Of(game, Red).CoupChance);
    }

    [Fact]
    public void Policies_cost_money_and_end_without_it()
    {
        var game = Start();
        game.Execute(new SetDomesticPolicy(Red, DomesticPolicy.Reforms));
        Run(game, 1);
        var economy = game.GetCountry(Red).Economy;
        Assert.Equal(economy.Budget.Taxes * 12 / 100, economy.Budget.DomesticPolicy);
        Assert.Equal(economy.Budget.DomesticPolicy, Of(game, Red).PolicyCosts[(int)DomesticPolicy.Reforms]);
        Assert.Equal(economy.Budget.Taxes - economy.Budget.DomesticPolicy, economy.Budget.Balance);

        var snapshot = game.CreateSnapshot();
        game = new GameSimulation(Scenario(), snapshot with
        {
            Economies = [.. snapshot.Economies.Select(entry => entry with { Money = 0, Spending = new(100, 0, 0, 0), Mode = EconomyMode.Peace })],
        });
        Run(game, Day);
        Assert.Equal(DomesticPolicy.None, Of(game, Red).State.Policy);
    }

    [Fact]
    public void Dissatisfied_people_follow_the_radicals()
    {
        Assert.True(ForceAfter(100) > ForceAfter(900) + 40);

        static int ForceAfter(int satisfaction)
        {
            var game = Change(Start(), Red, politics => politics with { NextElection = Later(5000) });
            for (var month = 0; month < 6; month++)
            {
                game = Change(game, Red, politics => politics with { Satisfaction = satisfaction });
                Run(game, Month);
            }

            return Of(game, Red).Parties.Single(party => party.Definition.Id == Force).Permille;
        }
    }

    [Fact]
    public void Who_rules_changes_what_the_country_can_do()
    {
        var usual = Change(Start(), Red, politics => politics with { Ruling = Force }).GetCountry(Red).Economy.DailyOutput;
        var left = Change(Start(), Red, politics => politics with { Ruling = Left });
        Assert.Equal(usual * 110 / 100, left.GetCountry(Red).Economy.DailyOutput);

        // Saving and loading must not add it twice.
        left = new GameSimulation(Scenario(), left.CreateSnapshot());
        Assert.Equal(usual * 110 / 100, left.GetCountry(Red).Economy.DailyOutput);
    }

    [Fact]
    public void Movements_like_their_own_kind()
    {
        var game = Start();
        Assert.Contains(new RelationReason(RelationReasonKind.Ideology, -10), game.GetRelation(Red, Blue).Reasons);
        game = Change(game, Red, politics => politics with { Ruling = Force });
        Assert.Contains(new RelationReason(RelationReasonKind.Ideology, 15), game.GetRelation(Red, Blue).Reasons);
    }

    [Theory]
    [InlineData(1000, false)]
    [InlineData(1300, true)]
    public void A_new_aggressive_government_arms_for_three_years_before_it_attacks(int days, bool attacks)
    {
        var world = Create("RRBB", [(Foot, 2), (Foot, 2), (Foot, 3)], _ => 10);
        PoliticsStart[] starts = [.. world.Countries.Select(country => new PoliticsStart(country.Id, GovernmentForm.Monarchy, Centre, 900, 0, null, [], []))];
        world = world with { Politics = Scenario().Politics! with { Starts = starts } };
        var snapshot = new GameSimulation(world, Red).CreateSnapshot();
        var game = new GameSimulation(world, snapshot with
        {
            Politics = [.. snapshot.Politics!.Select(politics => politics.Country == Blue ? politics with { Ruling = Force, RulingSince = GameTime.Start } : politics)],
        });

        Run(game, days * Day);

        Assert.Equal(attacks, game.TakeEvents().OfType<WarDeclared>().Any());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_much_milder_government_looks_for_no_victims(bool isMilder)
    {
        var world = Create("RRBB", [(Foot, 0), (Foot, 2), (Foot, 2), (Foot, 2), (Foot, 2)], _ => 10, new AiProfile(90, GameTime.Start));
        PoliticsStart[] starts = [.. world.Countries.Select(country => new PoliticsStart(country.Id, GovernmentForm.Dictatorship, Force, 900, 0, null, [], []))];
        world = world with { Politics = Scenario().Politics! with { Starts = starts } };
        var snapshot = new GameSimulation(world, Red).CreateSnapshot();
        var game = new GameSimulation(world, snapshot with
        {
            Politics = [.. snapshot.Politics!.Select(politics => politics.Country == Blue && isMilder ? politics with { Ruling = Centre, RulingSince = GameTime.Start } : politics)],
        });

        Run(game, 200 * Day);

        Assert.NotEqual(isMilder, game.TakeEvents().OfType<WarDeclared>().Any());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_much_milder_government_does_not_attack_a_rival_or_for_its_homeland(bool isMilder)
    {
        // Red holds blue homeland, and Blue is far stronger.
        var world = Create("RRBBB", [(Foot, 2), (Foot, 2), (Foot, 2), (Foot, 0)], _ => 10, new AiProfile(90, Later(9000)));
        PoliticsStart[] starts = [.. world.Countries.Select(country => country.Id == Red
            ? new PoliticsStart(Red, GovernmentForm.Democracy, Left, 900, 0, Later(1000), [], [])
            : new PoliticsStart(country.Id, GovernmentForm.Dictatorship, Force, 900, 0, null, [], []))];
        world = world with { Politics = Scenario().Politics! with { Starts = starts }, Order = new(GameTime.Start, 0) };
        var snapshot = new GameSimulation(world, Red).CreateSnapshot();
        var game = new GameSimulation(world, snapshot with
        {
            Owners = [.. snapshot.Owners.Select((owner, i) => i > 2 ? owner with { Country = Red } : owner)],
            Politics = [.. snapshot.Politics!.Select(politics => politics.Country == Blue && isMilder ? politics with { Ruling = Centre, RulingSince = GameTime.Start } : politics)],
        });

        Run(game, 4 * Month);

        Assert.NotEqual(isMilder, game.TakeEvents().OfType<WarDeclared>().Any(war => war.Attacker == Blue));
    }

    [Fact]
    public void Events_change_governments_and_ask_for_satisfaction()
    {
        var game = new GameSimulation(Scenario() with
        {
            Events = new(0, 5, [
                new(new("event.takeover"), "Machtwechsel", "Etwas geschieht.", EventTrigger.Date, Red, EventPartner.None, null, EventPlace.None, new(24), null, 0, 0, 50,
                    [new(EventConditionKind.Democracy), new(EventConditionKind.Dissatisfied, 600)],
                    [new("Ja", "Ja.", 1, [new(EventEffectKind.Government, Party: Force, Form: GovernmentForm.Dictatorship), new(EventEffectKind.Satisfaction, -70)])]),
                new(new("event.unhappy"), "Protest", "Etwas geschieht.", EventTrigger.Date, Red, EventPartner.None, null, EventPlace.None, new(24), null, 0, 0, 50,
                    [new(EventConditionKind.Dissatisfied, 300)], []),
            ]),
        }, Red);
        Run(game, Day + 1);

        Assert.Equal(CommandResult.Accepted, game.Execute(new DecideEvent(Red, Assert.Single(game.EventsOfPlayer).Open.Event, 0)));
        var state = Of(game, Red).State;
        Assert.Equal((GovernmentForm.Dictatorship, Force, null, 430), (state.Form, state.Ruling, state.NextElection, state.Satisfaction));
    }

    [Fact]
    public void A_game_from_before_continues_with_what_history_brought()
    {
        var scenario = Scenario() with
        {
            Events = new(0, 5, [
                new(new("event.takeover"), "Machtwechsel", "Etwas geschieht.", EventTrigger.Date, Red, EventPartner.None, null, EventPlace.None, new(24), new(2400), 0, 0, 50, [],
                    [new("Ja", "Ja.", 5, [new(EventEffectKind.Government, Party: Force, Form: GovernmentForm.Dictatorship)]), new("Nein", "Nein.", 1, [])]),
            ]),
        };
        var old = new GameSimulation(CreateWorld(), Red);
        Run(old, 200 * Day);
        var game = new GameSimulation(scenario, old.CreateSnapshot() with { Politics = null, Events = null });

        Assert.Equal((GovernmentForm.Dictatorship, Force), (Of(game, Red).State.Form, Of(game, Red).State.Ruling));
        Run(game, Month);
    }

    [Fact]
    public void Two_games_with_the_same_seed_have_the_same_politics()
    {
        var (first, second) = (new GameSimulation(Scenario(), Red, 7), new GameSimulation(Scenario(), Red, 7));
        Run(first, 24 * Month);
        Run(second, 7 * Month);
        second = new GameSimulation(Scenario(), second.CreateSnapshot());
        Run(second, 17 * Month);

        foreach (var (one, other) in first.CreateSnapshot().Politics!.Zip(second.CreateSnapshot().Politics!))
        {
            Assert.Equal(one.Support, other.Support);
            Assert.Equal(one with { Support = [] }, other with { Support = [] });
        }
    }

    [Fact]
    public void A_contradictory_game_is_rejected()
    {
        var snapshot = Start().CreateSnapshot();
        Rejects(politics => politics with { Satisfaction = 1001 });
        Rejects(politics => politics with { Ruling = new("party.nobody") });
        Rejects(politics => politics with { Support = Support(500, 100, 500) });
        Rejects(politics => politics with { NewFallen = -1 });
        Assert.Throws<ArgumentException>(() => new GameSimulation(Scenario(), snapshot with { Politics = [.. snapshot.Politics!.Skip(1)] }));

        void Rejects(Func<Politics, Politics> change) => Assert.Throws<ArgumentException>(
            () => new GameSimulation(Scenario(), snapshot with { Politics = [.. snapshot.Politics!.Select(change)] }));
    }

    private static PoliticsInfo Of(GameSimulation game, CountryId country) => game.GetCountry(country).Politics!;

    private static GameTime Later(int days) => new(days * Day);

    private static PartySupport[] Support(int centre, int force, int left) => [new(Centre, centre), new(Force, force), new(Left, left)];

    /// <summary>Red and Blue have 20 factories each and no divisions.</summary>
    private static WorldData CreateWorld() => Create("RRBB", [], _ => 10);

    private static WorldData Scenario()
    {
        var scenario = CreateWorld();
        PoliticsStart[] starts = [.. scenario.Countries.Select(country => country.Id == Red
            ? new PoliticsStart(Red, GovernmentForm.Democracy, Centre, 500, 0, Later(1000), Support(500, 100, 400), [new(Left, "Rote Linke")])
            : new PoliticsStart(country.Id, GovernmentForm.Dictatorship, Force, 500, 0, null, [], []))];
        return scenario with
        {
            Politics = new PoliticsRules(48, 20, 350, 250, [
                new(Centre, "Mitte", 0x808080, GovernmentForm.Democracy, false, 0, 400, [], []),
                new(Force, "Härte", 0x202020, GovernmentForm.Dictatorship, true, 30, 200, [], []),
                new(Left, "Linke", 0xc03030, GovernmentForm.Democracy, false, 0, 400, [new(ResearchEffectKind.Industry, 10)], [new(1933, 100), new(1943, 200)]),
            ], starts),
        };
    }

    private static GameSimulation Start() => new(Scenario(), Red);

    private static GameSimulation Change(GameSimulation game, CountryId country, Func<Politics, Politics> change)
    {
        var snapshot = game.CreateSnapshot();
        return new GameSimulation(Scenario(), snapshot with
        {
            Politics = [.. snapshot.Politics!.Select(politics => politics.Country == country ? change(politics) : politics)],
        });
    }

    private static void Run(GameSimulation game, int hours) => game.Advance(hours, TestContext.Current.CancellationToken);
}
