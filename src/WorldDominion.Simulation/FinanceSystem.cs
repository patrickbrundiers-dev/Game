using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Debts, interest and economic crises. The lender is the capital market, not another country. Crises begin by chance, more often
/// with high debts and with trading partners that are in one, and take a part of the output until they have passed.
/// </summary>
internal sealed class FinanceSystem(GameState state)
{
    private const int DaysPerYear = 365;
    private const int HoursPerDay = 24;

    /// <summary>Crises change once in this many days.</summary>
    private const int MonthDays = 30;

    /// <summary>A country that borrows by itself wants to have the needs of so many days in the treasury.</summary>
    private const int LeastDays = 10;

    /// <summary>Whatever goes beyond the needs of so many days pays back debts.</summary>
    private const int MostDays = 60;

    /// <summary>How much worse a crisis gets per month, and how much better when it passes by itself.</summary>
    private const int Worsening = 100;
    private const int Recovery = 20;

    /// <summary>Orders of the state help the factories out of a crisis, in percent.</summary>
    private const int RearmamentRecovery = 150;
    private const int WarRecovery = 200;
    private const int StimulusRecovery = 200;
    private const int SavingsRecovery = 50;

    /// <summary>What public works cost and what savings bring, in percent of the taxes.</summary>
    private const int StimulusPercent = 15;
    private const int SavingsPercent = 10;

    /// <summary>A crisis is at least this bad at its peak, and at most the sum of both by chance alone.</summary>
    private const int LeastPeak = 250;
    private const int PeakRange = 450;

    /// <summary>After a bankruptcy.</summary>
    private const int BankruptcyPeak = 800;
    private const int NoCreditDays = 5 * DaysPerYear;

    /// <summary>After a crisis a country is safe from the next one for some years.</summary>
    private const int SafeDays = 5 * DaysPerYear;

    /// <summary>Debts above this percentage make a crisis more likely, by this much in 10,000 per month and percent.</summary>
    private const int SafeDebtPercent = 60;
    private const int ChancePerDebtPercent = 1;

    /// <summary>What a crisis of all partners adds to the chance per month, in 10,000.</summary>
    private const int ContagionChance = 800;

    /// <summary>Trading partners matter this much, the rest is the state of the whole world.</summary>
    private const int PartnerPercent = 60;

    private const int ChanceRange = 10_000;

    /// <summary>What crises leave of the output, in thousandths.</summary>
    public static int GetOutput(FinanceRules? rules, CountryEconomy economy) =>
        rules is null ? Catalog.Unit : Catalog.Unit - (economy.Finances.Crisis * rules.CrisisLoss / 100);

    /// <summary>What a crisis takes from the output, in percent.</summary>
    public static int GetLoss(FinanceRules? rules, CountryEconomy economy) =>
        rules is null ? 0 : economy.Finances.Crisis * rules.CrisisLoss / Finances.WorstCrisis;

    /// <summary>Debts and crisis as they are at the start of the scenario. The caller has to call <see cref="IndustryMap.Forget"/>.</summary>
    public static void Begin(GameState state, GameTime now)
    {
        if (state.Catalog.Finance is not { } rules)
        {
            return;
        }

        foreach (var start in rules.Starts)
        {
            var country = state.World.IndexOf(start.Country);
            state.Economies[country].Finances = new Finances(
                state.Industry[country].Output * DaysPerYear * start.DebtPercent / 100, false, null, start.Crisis, 0, CrisisPolicy.None,
                start.Crisis == 0 ? now : null);
        }
    }

    public static CommandResult Borrow(GameState state, Borrow command)
    {
        var country = state.World.IndexOf(command.Issuer);
        if (command.Amount <= 0)
        {
            return CommandResult.InvalidValue;
        }

        if (command.Amount > GetCredit(state, country))
        {
            return CommandResult.NoCredit;
        }

        Lend(state.Economies[country], command.Amount);
        return CommandResult.Accepted;
    }

    public static CommandResult Repay(GameState state, RepayDebt command)
    {
        var economy = state.Economies[state.World.IndexOf(command.Issuer)];
        if (command.Amount <= 0 || command.Amount > economy.Finances.Debt)
        {
            return CommandResult.InvalidValue;
        }

        if (command.Amount > economy.Money)
        {
            return CommandResult.TooExpensive;
        }

        Lend(economy, -command.Amount);
        return CommandResult.Accepted;
    }

    public static CommandResult SetAutomatic(GameState state, SetAutomaticLoans command)
    {
        var economy = state.Economies[state.World.IndexOf(command.Issuer)];
        if (state.Catalog.Finance is null)
        {
            return CommandResult.NoCredit;
        }

        economy.Finances = economy.Finances with { BorrowsWhenShort = command.IsAutomatic };
        return CommandResult.Accepted;
    }

    public static CommandResult SetPolicy(GameState state, SetCrisisPolicy command)
    {
        var economy = state.Economies[state.World.IndexOf(command.Issuer)];
        if (!Enum.IsDefined(command.Policy))
        {
            return CommandResult.InvalidValue;
        }

        if (command.Policy != CrisisPolicy.None && economy.Finances.Crisis == 0)
        {
            return CommandResult.NoCrisis;
        }

        economy.Finances = economy.Finances with { Policy = command.Policy };
        return CommandResult.Accepted;
    }

    public static CommandResult Declare(GameState state, DeclareBankruptcy command)
    {
        var country = state.World.IndexOf(command.Issuer);
        if (state.Economies[country].Finances.Debt == 0)
        {
            return CommandResult.NoDebt;
        }

        GoBankrupt(state, country);
        return CommandResult.Accepted;
    }

    /// <summary>What is due before anything voluntary: the interest of the day.</summary>
    public long GetDailyInterest(int country) =>
        (long)((Int128)state.Economies[country].Finances.Debt * GetInterest(state, country) / Catalog.Unit / DaysPerYear);

    /// <summary>What public works cost and what savings bring with the taxes of a day.</summary>
    public static (long Stimulus, long Savings) GetPolicyMoney(long taxes) => (taxes * StimulusPercent / 100, taxes * SavingsPercent / 100);

    /// <summary>Debts in percent of the output of a year. A country without output has no percentage, only debts.</summary>
    public static int GetDebtPercent(GameState state, int country)
    {
        var year = state.Industry[country].Output * DaysPerYear;
        return year == 0 ? 0 : (int)Int128.Min(int.MaxValue, (Int128)state.Economies[country].Finances.Debt * 100 / year);
    }

    /// <summary>Everything about debts and crisis, ready for display, or null if the scenario has no rules for them.</summary>
    public FinanceInfo? Describe(int country)
    {
        if (state.Catalog.Finance is not { } rules)
        {
            return null;
        }

        var economy = state.Economies[country];
        var finances = economy.Finances;
        var taxes = economy.Budget.Taxes > 0
            ? economy.Budget.Taxes
            : EconomySystem.GetIncome(state.Industry[country].Output, economy.Mode);
        var (stimulus, savings) = GetPolicyMoney(taxes);
        var months = finances.Crisis == 0 ? 0
            : DivideUp(Math.Max(0, finances.CrisisPeak - finances.Crisis), Worsening)
                + DivideUp(Math.Max(finances.Crisis, finances.CrisisPeak), GetRecovery(economy));
        return new FinanceInfo(
            finances,
            state.Industry[country].Output * DaysPerYear,
            GetDebtPercent(state, country),
            GetInterest(state, country),
            GetDailyInterest(country),
            GetCredit(state, country),
            rules.BankruptcyPercent,
            GetLoss(rules, economy),
            months,
            stimulus,
            savings);

        static int DivideUp(int amount, int part) => (amount + part - 1) / part;
    }

    /// <summary>Closes the day of every country: interest, the policy against the crisis, loans and bankruptcies.</summary>
    public void CloseDay(TradeSystem trade)
    {
        if (state.Catalog.Finance is not { } rules)
        {
            return;
        }

        for (var country = 0; country < state.Economies.Count; country++)
        {
            CloseDay(rules, country);
        }

        if (state.Now.HoursSinceStart / HoursPerDay % MonthDays == 0)
        {
            ChangeCrises(rules, trade);
        }
    }

    private void CloseDay(FinanceRules rules, int country)
    {
        var economy = state.Economies[country];
        var output = state.Industry[country].Output;
        if (output == 0)
        {
            return;
        }

        // Whatever the treasury cannot pay is added to the debts.
        var interest = GetDailyInterest(country);
        var paid = Math.Min(interest, economy.Money);
        economy.Money -= paid;
        economy.Finances = economy.Finances with { Debt = economy.Finances.Debt + interest - paid };
        economy.Budget = economy.Budget with { Interest = paid, CrisisPolicy = Act(economy) };

        if (economy.Finances.BorrowsWhenShort)
        {
            var need = EconomySystem.GetIncome(output, economy.Mode) + EconomySystem.GetPay(state.ArmyOf(state.World.Countries[country].Id));
            var loan = economy.Money < need * LeastDays
                ? Math.Min((need * LeastDays) - economy.Money, GetCredit(state, country))
                : -Math.Min(economy.Finances.Debt, Math.Max(0, economy.Money - (need * MostDays)));
            Lend(economy, loan);
            economy.Budget = economy.Budget with { Loans = loan };
        }

        // In a war the creditors wait.
        if (GetDebtPercent(state, country) >= rules.BankruptcyPercent && !state.EnemiesOf(state.World.Countries[country].Id).Any())
        {
            GoBankrupt(state, country);
        }
    }

    /// <returns>What the policy against the crisis brings the treasury, negative if it costs money.</returns>
    private static long Act(CountryEconomy economy)
    {
        var (stimulus, savings) = GetPolicyMoney(economy.Budget.Taxes);
        switch (economy.Finances.Policy)
        {
            case CrisisPolicy.Savings:
                economy.Money += savings;
                return savings;
            case CrisisPolicy.Stimulus when economy.Money >= stimulus:
                economy.Money -= stimulus;
                return -stimulus;
            case CrisisPolicy.Stimulus:
                // Without money the works come to an end.
                economy.Finances = economy.Finances with { Policy = CrisisPolicy.None };
                return 0;
            default:
                return 0;
        }
    }

    private void ChangeCrises(FinanceRules rules, TradeSystem trade)
    {
        // Everybody looks at the others as they were at the beginning of the month.
        var before = state.Economies.Select(economy => economy.Finances.Crisis).ToArray();
        var (weight, sum) = (0L, 0L);
        for (var country = 0; country < before.Length; country++)
        {
            var industry = state.Industry[country].Industry;
            weight += industry;
            sum += (long)industry * before[country];
        }

        var world = weight == 0 ? 0 : (int)(sum / weight);
        for (var country = 0; country < before.Length; country++)
        {
            var economy = state.Economies[country];
            if (before[country] > 0)
            {
                Continue(country, economy);
            }
            else if (state.Industry[country].Industry > 0 && IsAtRisk(economy))
            {
                var (partners, worst) = trade.GetCrisisOfPartners(country, before);
                var contagion = ((partners * PartnerPercent) + (world * (100 - PartnerPercent))) / 100;
                var debts = Math.Max(0, GetDebtPercent(state, country) - SafeDebtPercent) * ChancePerDebtPercent;
                var chance = rules.CrisisChance + debts + (contagion * ContagionChance / Finances.WorstCrisis);
                if (state.Events.Draw(ChanceRange) < chance)
                {
                    BeginCrisis(state, country, LeastPeak + state.Events.Draw(PeakRange), worst);
                }
            }
        }

        state.Industry.Forget();
    }

    /// <summary>In a war economy the state buys everything, and after a crisis whatever was weak is gone.</summary>
    private bool IsAtRisk(CountryEconomy economy) =>
        economy.Mode != EconomyMode.War
        && !(economy.Finances.LastCrisis is { } last && last.HoursSinceStart + (SafeDays * HoursPerDay) > state.Now.HoursSinceStart);

    private void Continue(int country, CountryEconomy economy)
    {
        var finances = economy.Finances;
        if (finances.CrisisPeak > 0)
        {
            var worse = Math.Min(finances.Crisis + Worsening, finances.CrisisPeak);
            economy.Finances = finances with { Crisis = worse, CrisisPeak = worse == finances.CrisisPeak ? 0 : finances.CrisisPeak };
            return;
        }

        var left = Math.Max(0, finances.Crisis - GetRecovery(economy));
        economy.Finances = finances with { Crisis = left };
        if (left == 0)
        {
            economy.Finances = economy.Finances with { Policy = CrisisPolicy.None, LastCrisis = state.Now };
            state.Report(new CrisisEnded(state.Now, state.World.Countries[country].Id));
        }
    }

    /// <summary>How much better a crisis gets per month once it passes.</summary>
    private static int GetRecovery(CountryEconomy economy)
    {
        var byState = economy.Mode switch
        {
            EconomyMode.Peace => 100,
            EconomyMode.Rearmament => RearmamentRecovery,
            _ => WarRecovery,
        };
        var byPolicy = economy.Finances.Policy switch
        {
            CrisisPolicy.Stimulus => StimulusRecovery,
            CrisisPolicy.Savings => SavingsRecovery,
            _ => 100,
        };
        return Recovery * byState * byPolicy / 100 / 100;
    }

    private static void BeginCrisis(GameState state, int country, int peak, int? from)
    {
        var economy = state.Economies[country];
        economy.Finances = economy.Finances with { Crisis = Math.Min(Worsening, peak), CrisisPeak = peak };
        state.Report(new CrisisBegan(
            state.Now, state.World.Countries[country].Id, from is { } other ? state.World.Countries[other].Id : null));
    }

    /// <summary>The debts are gone, but so is all trust.</summary>
    private static void GoBankrupt(GameState state, int country)
    {
        var economy = state.Economies[country];
        economy.Finances = economy.Finances with
        {
            Debt = 0,
            NoCreditUntil = new GameTime(Math.Min(state.Now.HoursSinceStart + (NoCreditDays * HoursPerDay), GameTime.End.HoursSinceStart)),
            Crisis = Math.Max(economy.Finances.Crisis, Worsening),
            CrisisPeak = economy.Finances.Crisis >= BankruptcyPeak ? 0 : BankruptcyPeak,
        };
        state.Industry.Forget();
        state.Report(new CountryBankrupt(state.Now, state.World.Countries[country].Id));
    }

    /// <summary>What a country can still borrow.</summary>
    private static long GetCredit(GameState state, int country)
    {
        var finances = state.Economies[country].Finances;
        if (state.Catalog.Finance is not { } rules || finances.NoCreditUntil > state.Now)
        {
            return 0;
        }

        return Math.Max(0, (state.Industry[country].Output * DaysPerYear * rules.CreditPercent / 100) - finances.Debt);
    }

    /// <summary>Interest per year in thousandths.</summary>
    private static int GetInterest(GameState state, int country) =>
        state.Catalog.Finance is { } rules
            ? rules.BaseInterest
                + (int)Math.Min(1000L, (long)rules.DebtInterest * GetDebtPercent(state, country) / 100)
                + (rules.CrisisInterest * state.Economies[country].Finances.Crisis / Finances.WorstCrisis)
            : 0;

    /// <summary>Money from the capital market, or back to it if the amount is negative.</summary>
    private static void Lend(CountryEconomy economy, long amount)
    {
        economy.Money += amount;
        economy.Finances = economy.Finances with { Debt = economy.Finances.Debt + amount };
    }
}
