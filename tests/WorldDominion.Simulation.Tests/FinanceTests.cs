using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

public class FinanceTests
{
    private const int Day = 24;
    private const int Month = 30 * Day;

    /// <summary>Red and Blue have 20 factories each, so the output of a year is 7,300 factory days.</summary>
    private const long Year = 7_300_000;

    [Fact]
    public void Loans_fill_the_treasury_up_to_the_limit()
    {
        var game = Start();
        var before = game.GetCountry(Red).Economy;
        Assert.Equal((0, Year * 120 / 100, 30), (before.Finance!.DebtPercent, before.Finance.Credit, before.Finance.Interest));

        Assert.Equal(CommandResult.InvalidValue, game.Execute(new Borrow(Red, 0)));
        Assert.Equal(CommandResult.NoCredit, game.Execute(new Borrow(Red, before.Finance.Credit + 1)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new Borrow(Red, Year / 2)));

        var after = game.GetCountry(Red).Economy;
        Assert.Equal(before.Money + (Year / 2), after.Money);
        Assert.Equal((Year / 2, 50, 50), (after.Finance!.State.Debt, after.Finance.DebtPercent, after.Finance.Interest));
        Assert.Equal(before.Finance.Credit - (Year / 2), after.Finance.Credit);
    }

    [Fact]
    public void Debts_cost_interest_until_they_are_paid_back()
    {
        var game = Start();
        game.Execute(new Borrow(Red, Year / 2));
        var before = game.GetCountry(Red).Economy;

        Run(game, 1);

        // 5 % of half a year's output, spread over 365 days.
        var after = game.GetCountry(Red).Economy;
        Assert.Equal((500, 500L), (after.Budget.Interest, after.Finance!.DailyInterest));
        Assert.Equal(before.Money + after.Budget.Taxes - 500, after.Money);
        Assert.Equal(after.Budget.Taxes - 500, after.Budget.Balance);

        Assert.Equal(CommandResult.InvalidValue, game.Execute(new RepayDebt(Red, (Year / 2) + 1)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new RepayDebt(Red, -1)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new RepayDebt(Red, Year / 2)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new RepayDebt(Red, 1)));
        Assert.Equal(0, game.GetCountry(Red).Economy.Finance!.State.Debt);
    }

    [Fact]
    public void Nobody_repays_with_money_that_he_does_not_have()
    {
        var game = Change(Start(), Red, economy => economy with { Money = 10, Finances = new(100, false, null, 0, 0, CrisisPolicy.None, null) });

        Assert.Equal(CommandResult.TooExpensive, game.Execute(new RepayDebt(Red, 11)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new RepayDebt(Red, 10)));
        Assert.Equal((0L, 90L), (game.GetCountry(Red).Economy.Money, game.GetCountry(Red).Economy.Finance!.State.Debt));
    }

    [Fact]
    public void An_empty_treasury_borrows_by_itself_and_a_full_one_pays_back()
    {
        var game = Change(Start(), Red, economy => economy with { Money = 0 });
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetAutomaticLoans(Red, true)));

        Run(game, 1);

        // Ten days of half the output, of which the taxes of the day are there already.
        var poor = game.GetCountry(Red).Economy;
        Assert.Equal(100_000, poor.Money);
        Assert.Equal((100_000 - poor.Budget.Taxes, poor.Budget.Loans), (poor.Finance!.State.Debt, poor.Finance.State.Debt));

        game = Change(game, Red, economy => economy with { Money = 1_000_000 });
        Run(game, Day);
        var rich = game.GetCountry(Red).Economy;
        Assert.Equal((0L, -poor.Finance.State.Debt), (rich.Finance!.State.Debt, rich.Budget.Loans));
    }

    [Fact]
    public void Interest_that_nobody_can_pay_becomes_debt()
    {
        // The day's taxes are 20,000, and 10 % interest on such debts is far more than that.
        var data = Data() with { Finance = Rules() with { BaseInterest = 1000, BankruptcyPercent = 200 } };
        var game = Change(new GameSimulation(data, Red), Red, economy => economy with
        {
            Money = 0,
            Finances = new(Year * 3 / 2, false, null, 0, 0, CrisisPolicy.None, null),
        }, data);

        Run(game, 1);

        var after = game.GetCountry(Red).Economy;
        Assert.Equal(0, after.Money);
        Assert.Equal(20_000, after.Budget.Interest);
        Assert.True(after.Finance!.State.Debt > Year * 3 / 2);
    }

    [Fact]
    public void Too_many_debts_end_in_bankruptcy_but_not_during_a_war()
    {
        static EconomySnapshot Ruin(EconomySnapshot economy) => economy with { Finances = new(Year * 2, false, null, 0, 0, CrisisPolicy.None, null) };
        var war = Change(Start(), Red, Ruin);
        war.Execute(new DeclareWar(Red, Blue));
        Run(war, 1);
        Assert.True(war.GetCountry(Red).Economy.Finance!.State.Debt > 0);

        var peace = Change(Start(), Red, Ruin);
        Run(peace, 1);

        Assert.Contains(new CountryBankrupt(new GameTime(1), Red), peace.TakeEvents());
        var finance = peace.GetCountry(Red).Economy.Finance!;
        Assert.Equal((0L, 0L, 200, 800), (finance.State.Debt, finance.Credit, finance.State.Crisis, finance.State.CrisisPeak));
        Assert.Equal(new GameTime((5 * 365 * Day) + 1), finance.State.NoCreditUntil);
        Assert.Equal(CommandResult.NoCredit, peace.Execute(new Borrow(Red, 1)));
    }

    [Fact]
    public void A_country_can_declare_itself_bankrupt()
    {
        var game = Start();
        Assert.Equal(CommandResult.NoDebt, game.Execute(new DeclareBankruptcy(Red)));
        game.Execute(new Borrow(Red, 1000));

        Assert.Equal(CommandResult.Accepted, game.Execute(new DeclareBankruptcy(Red)));

        Assert.Equal(0, game.GetCountry(Red).Economy.Finance!.State.Debt);
        Assert.Contains(game.News, item => item is { Kind: NewsKind.Bankruptcy, Importance: > 50 } && item.First == Red);
    }

    [Fact]
    public void A_crisis_takes_output_gets_worse_and_passes()
    {
        var game = Crisis(Start(), 400, 600);
        Assert.Equal(20_000 * 88 / 100 / 2, game.GetCountry(Red).Economy.DailyOutput);
        Assert.Equal((12, 2 + 20), (game.GetCountry(Red).Economy.Finance!.LostPercent, game.GetCountry(Red).Economy.Finance!.MonthsLeft));

        Run(game, 2 * Month);
        Assert.Equal((600, 0), (StateOf(game).Crisis, StateOf(game).CrisisPeak));
        Assert.Equal(20_000 * 82 / 100 / 2, game.GetCountry(Red).Economy.DailyOutput);

        // Rearmament helps: 30 points per month instead of 20.
        Run(game, 20 * Month);
        Assert.Equal((0, 10_000L), (StateOf(game).Crisis, game.GetCountry(Red).Economy.DailyOutput));
        Assert.Contains(game.TakeEvents(), happened => happened is CrisisEnded { Country: var country } && country == Red);
        Assert.NotNull(StateOf(game).LastCrisis);
    }

    [Fact]
    public void The_government_can_fight_a_crisis_or_save_money()
    {
        var game = Start();
        Assert.Equal(CommandResult.NoCrisis, game.Execute(new SetCrisisPolicy(Red, CrisisPolicy.Stimulus)));

        var results = Enum.GetValues<CrisisPolicy>().ToDictionary(policy => policy, policy =>
        {
            var one = Crisis(Start(), 600, 0);
            Assert.Equal(CommandResult.InvalidValue, one.Execute(new SetCrisisPolicy(Red, (CrisisPolicy)9)));
            Assert.Equal(CommandResult.Accepted, one.Execute(new SetCrisisPolicy(Red, policy)));
            Run(one, 2 * Month);
            return one.GetCountry(Red).Economy;
        });

        Assert.Equal([540, 480, 570], results.Values.Select(economy => economy.Finance!.State.Crisis));
        Assert.Equal(0, results[CrisisPolicy.None].Budget.CrisisPolicy);
        Assert.Equal(-results[CrisisPolicy.Stimulus].Budget.Taxes * 15 / 100, results[CrisisPolicy.Stimulus].Budget.CrisisPolicy);
        Assert.Equal(results[CrisisPolicy.Savings].Budget.Taxes * 10 / 100, results[CrisisPolicy.Savings].Budget.CrisisPolicy);
    }

    [Fact]
    public void Public_works_end_without_money_and_with_the_crisis()
    {
        var poor = Crisis(Start(), 600, 0);
        poor.Execute(new SetCrisisPolicy(Red, CrisisPolicy.Stimulus));
        poor = Change(poor, Red, economy => economy with { Money = 0, Spending = new(100, 0, 0, 0) });
        Run(poor, 1);
        Assert.Equal(CrisisPolicy.None, StateOf(poor).Policy);

        var brief = Crisis(Start(), 10, 0);
        brief.Execute(new SetCrisisPolicy(Red, CrisisPolicy.Stimulus));
        Run(brief, Month);
        Assert.Equal((0, CrisisPolicy.None), (StateOf(brief).Crisis, StateOf(brief).Policy));
    }

    [Fact]
    public void Debts_and_partners_in_a_crisis_make_a_crisis_more_likely()
    {
        var calm = Count(partner: 0, debt: 0);
        var indebted = Count(partner: 0, debt: Year * 110 / 100);
        var infected = Count(partner: 1000, debt: 0);

        Assert.Equal(0, calm);
        Assert.InRange(indebted, 5, 60);
        Assert.InRange(infected, 5, 60);

        // How often a crisis begins in Red in 24 months, in 100 games.
        static int Count(int partner, long debt) => Enumerable.Range(0, 100).Count(seed =>
        {
            var data = Data() with { Finance = Rules() with { BaseInterest = 0, DebtInterest = 0, CrisisInterest = 0 } };
            var game = new GameSimulation(data, Red, seed);
            game = Change(game, Red, economy => economy with { Finances = economy.Finances with { Debt = debt } }, data);
            game = Change(game, Blue, economy => economy with { Finances = economy.Finances with { Crisis = partner } }, data);
            Run(game, 24 * Month);
            return game.TakeEvents().Any(happened => happened is CrisisBegan { Country: var country } && country == Red);
        });
    }

    [Fact]
    public void News_name_the_trading_partner_that_brought_the_crisis()
    {
        var ore = new GoodId("good.ore");
        var data = Data() with { Goods = [new GoodDefinition(ore, "Erz", 1, 0, [])], Finance = Rules() with { CrisisChance = 10_000 } };
        data = data with { Provinces = [.. data.Provinces.Select((province, i) => province with { Deposits = i == 2 ? [new GoodAmount(ore, 50)] : [] })] };
        var game = Change(new GameSimulation(data, Red), Blue, economy => economy with { Finances = economy.Finances with { Crisis = 900 } }, data);
        game = Change(game, Red, economy => economy with { Goods = [new GoodSnapshot(ore, 0, 100_000, true, true)] }, data);

        Run(game, 1);

        Assert.Contains(new CrisisBegan(new GameTime(1), Red, Blue), game.TakeEvents());
        Assert.Contains(game.News, item => item.Kind == NewsKind.Crisis && item.First == Red && item.Second == Blue);
    }

    [Fact]
    public void After_a_crisis_a_country_is_safe_for_five_years()
    {
        var data = Data() with { Finance = Rules() with { CrisisChance = 10_000, Starts = [new(Red, 0, 0)] } };
        var game = new GameSimulation(data, Red);

        Run(game, 5 * 365 * Day);
        Assert.Equal(0, StateOf(game).Crisis);

        Run(game, Month + Day);
        Assert.True(StateOf(game).Crisis > 0);
    }

    [Fact]
    public void The_scenario_tells_debts_and_crises_at_the_start()
    {
        var game = new GameSimulation(Data() with { Finance = Rules() with { Starts = [new(Blue, 40, 500)] } }, Red);

        var (red, blue) = (game.GetCountry(Red).Economy.Finance!, game.GetCountry(Blue).Economy.Finance!);
        Assert.Equal((0L, 0), (red.State.Debt, red.State.Crisis));
        Assert.Equal((Year * 40 / 100, 500, 15), (blue.State.Debt, blue.State.Crisis, blue.LostPercent));

        // The debts were made with the output of better times.
        Assert.Equal(47, blue.DebtPercent);
    }

    [Fact]
    public void Defeat_wipes_out_the_debts()
    {
        var data = Create("RRB", [(Tank, 1)], _ => 10) with { Finance = Rules() };
        var game = Change(new GameSimulation(data, Red), Blue, economy => economy with { Finances = new(1000, false, null, 300, 0, CrisisPolicy.None, null) }, data);
        game.Execute(new DeclareWar(Red, Blue));
        game.Execute(new MoveDivision(Red, new(1), Province(2)));

        Run(game, 20 * Day);

        Assert.Equal(0, game.GetCountry(Blue).ProvinceCount);
        Assert.Equal(default, StateOf(game, Blue));
        Assert.Equal(0, StateOf(game).Debt);
    }

    [Fact]
    public void The_computer_fights_a_crisis_with_little_debt_and_saves_with_much()
    {
        Assert.Equal(CrisisPolicy.Stimulus, Lead(0).State.Policy);
        Assert.Equal(CrisisPolicy.Savings, Lead(Year).State.Policy);

        static FinanceInfo Lead(long debt)
        {
            var game = Change(Start(), Blue, economy => economy with { Finances = new(debt, false, null, 900, 0, CrisisPolicy.None, null) });
            Run(game, 2 * Month);
            return game.GetCountry(Blue).Economy.Finance!;
        }
    }

    [Fact]
    public void The_computer_borrows_in_need_and_pays_back_when_it_is_rich()
    {
        var game = Change(Start(), Blue, economy => economy with { Money = 0 });
        Run(game, Month + 1);
        Assert.True(StateOf(game, Blue).BorrowsWhenShort || StateOf(game, Blue).Debt > 0 || game.GetCountry(Blue).Economy.Money > 0);

        game = Change(Start(), Blue, economy => economy with { Money = Year * 3, Finances = economy.Finances with { Debt = Year / 2 } });
        Run(game, 3 * Month);
        Assert.True(StateOf(game, Blue).Debt < Year / 2);
    }

    [Fact]
    public void Games_continue_the_same_after_saving_and_broken_finances_are_refused()
    {
        var game = Crisis(Start(), 400, 600);
        game.Execute(new Borrow(Red, Year / 2));
        game.Execute(new SetAutomaticLoans(Red, true));
        Run(game, 5 * Day);
        var saved = game.CreateSnapshot();
        var copy = new GameSimulation(Data() with { Finance = Rules() }, saved);
        Run(game, 4 * Month);
        Run(copy, 4 * Month);
        Assert.Equal(StateOf(game), StateOf(copy));
        Assert.Equal(game.GetCountry(Red).Economy.Money, copy.GetCountry(Red).Economy.Money);

        foreach (var broken in new Finances[]
        {
            new(-1, false, null, 0, 0, CrisisPolicy.None, null), new(0, false, null, 1001, 0, CrisisPolicy.None, null),
            new(0, false, null, 0, -1, CrisisPolicy.None, null), new(0, false, null, 1, 0, (CrisisPolicy)7, null),
        })
        {
            Assert.Throws<ArgumentException>(() => Change(Start(), Red, economy => economy with { Finances = broken }));
        }
    }

    [Fact]
    public void Without_rules_there_are_no_loans()
    {
        var game = new GameSimulation(Data() with { Finance = null }, Red);

        Assert.Null(game.GetCountry(Red).Economy.Finance);
        Assert.Equal(CommandResult.NoCredit, game.Execute(new Borrow(Red, 1)));
        Assert.Equal(CommandResult.NoCredit, game.Execute(new SetAutomaticLoans(Red, true)));
    }

    private static FinanceRules Rules() => new(30, 40, 30, 120, 150, 30, 0, []);

    private static WorldData Data()
    {
        var data = Create("RRBB", [], _ => 10);
        return data with
        {
            Countries = [.. data.Countries.Select(country => country with { Economy = EconomyMode.Rearmament })],
            Finance = Rules(),
        };
    }

    private static GameSimulation Start() => new(Data(), Red);

    private static Finances StateOf(GameSimulation game, CountryId? country = null) => game.GetCountry(country ?? Red).Economy.Finance!.State;

    private static GameSimulation Crisis(GameSimulation game, int crisis, int peak) =>
        Change(game, Red, economy => economy with { Finances = economy.Finances with { Crisis = crisis, CrisisPeak = peak } });

    /// <summary>Loads the game again with another economy of a country. The scenario is the usual one unless told otherwise.</summary>
    private static GameSimulation Change(GameSimulation game, CountryId country, Func<EconomySnapshot, EconomySnapshot> change, WorldData? data = null)
    {
        var saved = game.CreateSnapshot();
        return new GameSimulation(
            data ?? Data(), saved with { Economies = [.. saved.Economies.Select(economy => economy.Country == country ? change(economy) : economy)] });
    }

    private static void Run(GameSimulation game, int hours) => game.Advance(hours);
}
