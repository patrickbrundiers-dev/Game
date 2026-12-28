using WorldDominion.Contracts;

namespace WorldDominion.Infrastructure.Scenarios;

/// <summary>Rules for debts and crises as they stand in a file. The hand-written source of a scenario uses the same form.</summary>
/// <param name="BaseInterest">See <see cref="FinanceRules"/>.</param>
/// <param name="DebtInterest">See <see cref="FinanceRules"/>.</param>
/// <param name="CrisisInterest">See <see cref="FinanceRules"/>.</param>
/// <param name="CreditPercent">See <see cref="FinanceRules"/>.</param>
/// <param name="BankruptcyPercent">See <see cref="FinanceRules"/>.</param>
/// <param name="CrisisLoss">See <see cref="FinanceRules"/>.</param>
/// <param name="CrisisChance">See <see cref="FinanceRules"/>.</param>
/// <param name="Starts">Countries that have debts or are in a crisis at the start.</param>
public sealed record FinanceRulesModel(
    int BaseInterest,
    int DebtInterest,
    int CrisisInterest,
    int CreditPercent,
    int BankruptcyPercent,
    int CrisisLoss,
    int CrisisChance,
    IReadOnlyList<FinanceStartModel> Starts)
{
    /// <summary>The rules that the file describes.</summary>
    public FinanceRules ToRules() => new(
        BaseInterest, DebtInterest, CrisisInterest, CreditPercent, BankruptcyPercent, CrisisLoss, CrisisChance,
        [.. Starts.Select(start => new FinanceStart(new(start.Country), start.Debt, start.Crisis)).OrderBy(start => start.Country)]);

    /// <summary>The form for the file.</summary>
    public static FinanceRulesModel From(FinanceRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return new(
            rules.BaseInterest, rules.DebtInterest, rules.CrisisInterest, rules.CreditPercent, rules.BankruptcyPercent, rules.CrisisLoss,
            rules.CrisisChance, [.. rules.Starts.Select(start => new FinanceStartModel(start.Country.Value, start.DebtPercent, start.Crisis))]);
    }
}

/// <summary>How a country stands at the start, in a file.</summary>
/// <param name="Country">ID of the country.</param>
/// <param name="Debt">Debts in percent of the output of a year.</param>
/// <param name="Crisis">How bad its crisis is.</param>
public sealed record FinanceStartModel(string Country, int Debt = 0, int Crisis = 0);
