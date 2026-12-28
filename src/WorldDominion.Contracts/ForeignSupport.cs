namespace WorldDominion.Contracts;

/// <summary>
/// A country helps another one in its war, or the people of a colony or a conquered country against their ruler, without fighting itself.
/// It stays in the books as long as the war goes on, even if nothing is sent any more, because the other side does not forget at once.
/// </summary>
/// <param name="Supporter">Who helps.</param>
/// <param name="Recipient">Who gets the help. A country that does not exist stands for the movement that wants it.</param>
/// <param name="Since">When it began.</param>
/// <param name="MoneyPercent">Share of the supporter's taxes that goes there.</param>
/// <param name="ArmsPercent">Share of the supporter's work for the state that goes into arms for the recipient.</param>
/// <param name="Tension">How much it strains the relation to the other side, from 0 to <see cref="Full"/>.</param>
/// <param name="Money">All money sent so far, in thousandths.</param>
/// <param name="Arms">All work in the arms sent so far, in thousandths of a factory day.</param>
public readonly record struct ForeignSupport(
    CountryId Supporter, CountryId Recipient, GameTime Since, int MoneyPercent, int ArmsPercent, int Tension = 0, long Money = 0, long Arms = 0)
{
    /// <summary>At this tension the other side has had enough. No treaty holds it back any longer.</summary>
    public const int Full = 1000;

    /// <summary>From this tension on, everybody knows about the support.</summary>
    public const int Known = 200;

    /// <summary>The largest share that one recipient can get.</summary>
    public const int MostPercent = 20;

    /// <summary>The largest share that all recipients of a country can get together.</summary>
    public const int MostTotalPercent = 30;

    /// <summary>Whether money or arms are being sent.</summary>
    public bool IsActive => MoneyPercent > 0 || ArmsPercent > 0;
}

/// <summary>Support for a war or a movement, ready for display.</summary>
/// <param name="Support">What is sent.</param>
/// <param name="Against">Against whom it goes, sorted by ID.</param>
/// <param name="Volunteers">Divisions of the supporter that fight for the recipient.</param>
/// <param name="TensionPerMonth">How the tension changes per month.</param>
/// <param name="UnrestPerMonth">Points of <see cref="Unrest"/> that it adds per month, if it goes to a movement.</param>
public sealed record SupportInfo(ForeignSupport Support, IReadOnlyList<CountryId> Against, int Volunteers, int TensionPerMonth, int UnrestPerMonth);
