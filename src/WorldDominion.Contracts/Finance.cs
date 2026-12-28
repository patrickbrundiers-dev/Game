namespace WorldDominion.Contracts;

/// <summary>What a government does about an economic crisis.</summary>
public enum CrisisPolicy
{
    /// <summary>It waits until the crisis passes.</summary>
    None,

    /// <summary>It spends money on public works, so that the crisis passes faster.</summary>
    Stimulus,

    /// <summary>It saves money, but the crisis lasts longer.</summary>
    Savings,
}

/// <summary>Rules of a scenario for debts and economic crises. Without them there are neither.</summary>
/// <param name="BaseInterest">Interest per year on the first debts, in thousandths.</param>
/// <param name="DebtInterest">Additional interest per year in thousandths when debts reach the output of a whole year.</param>
/// <param name="CrisisInterest">Additional interest per year in thousandths in the worst crisis.</param>
/// <param name="CreditPercent">The most that a country can borrow, in percent of the output of a year.</param>
/// <param name="BankruptcyPercent">Debts at which a country in peace is bankrupt, in percent of the output of a year.</param>
/// <param name="CrisisLoss">What the worst crisis takes from the output, in percent.</param>
/// <param name="CrisisChance">Chance per month in 10,000 that a crisis begins in a country without debts whose partners do well.</param>
/// <param name="Starts">Countries that have debts or are in a crisis at the start, sorted by ID.</param>
public sealed record FinanceRules(
    int BaseInterest,
    int DebtInterest,
    int CrisisInterest,
    int CreditPercent,
    int BankruptcyPercent,
    int CrisisLoss,
    int CrisisChance,
    IReadOnlyList<FinanceStart> Starts);

/// <summary>How a country stands at the start.</summary>
/// <param name="Country">The country.</param>
/// <param name="DebtPercent">Its debts in percent of the output of a year.</param>
/// <param name="Crisis">How bad its crisis is, up to <see cref="Finances.WorstCrisis"/>. It is about to pass. With 0 the country has just overcome one and is safe for some years.</param>
public sealed record FinanceStart(CountryId Country, int DebtPercent, int Crisis);

/// <summary>Debts and crisis of a country in the middle of a game.</summary>
/// <param name="Debt">What it owes, in thousandths.</param>
/// <param name="BorrowsWhenShort">Whether it borrows by itself when the treasury runs low, and pays back when it is well filled.</param>
/// <param name="NoCreditUntil">After a bankruptcy nobody lends it money before this time.</param>
/// <param name="Crisis">How bad its economic crisis is, from 0 to <see cref="WorstCrisis"/>.</param>
/// <param name="CrisisPeak">The crisis gets worse until it is this bad. 0 once it passes.</param>
/// <param name="Policy">What it does about the crisis.</param>
/// <param name="LastCrisis">When its last crisis ended, if there was one.</param>
public readonly record struct Finances(
    long Debt, bool BorrowsWhenShort, GameTime? NoCreditUntil, int Crisis, int CrisisPeak, CrisisPolicy Policy, GameTime? LastCrisis)
{
    /// <summary>No crisis is worse.</summary>
    public const int WorstCrisis = 1000;
}

/// <summary>Debts and crisis of a country, ready for display. Money is counted in thousandths.</summary>
/// <param name="State">What is saved about them.</param>
/// <param name="YearlyOutput">The output of a year, by which its debts are measured.</param>
/// <param name="DebtPercent">Its debts in percent of the output of a year.</param>
/// <param name="Interest">Interest per year in thousandths.</param>
/// <param name="DailyInterest">What it owes per day for that.</param>
/// <param name="Credit">What it can still borrow.</param>
/// <param name="BankruptcyPercent">Debts at which it is bankrupt in peace.</param>
/// <param name="LostPercent">What the crisis takes from its output.</param>
/// <param name="MonthsLeft">When the crisis will be over if nothing changes, or 0 without one.</param>
/// <param name="DailyStimulus">What public works cost per day, or would cost.</param>
/// <param name="DailySavings">What savings bring per day, or would bring.</param>
public sealed record FinanceInfo(
    Finances State,
    long YearlyOutput,
    int DebtPercent,
    int Interest,
    long DailyInterest,
    long Credit,
    int BankruptcyPercent,
    int LostPercent,
    int MonthsLeft,
    long DailyStimulus,
    long DailySavings);
