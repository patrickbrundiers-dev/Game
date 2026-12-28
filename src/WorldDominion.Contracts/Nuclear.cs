namespace WorldDominion.Contracts;

/// <summary>
/// The nuclear weapons of a country. A warhead in the game stands for several real ones, so arsenals stay small numbers.
/// </summary>
/// <param name="Country">The country.</param>
/// <param name="Percent">Share of its work for the state that goes into the programme, up to <see cref="MostPercent"/>.</param>
/// <param name="HasPlants">Whether it has the plants without which it cannot make any warheads.</param>
/// <param name="Work">What is done for the plants or for the next warhead, in thousandths of a factory day.</param>
/// <param name="Warheads">Warheads that are ready.</param>
/// <param name="Retaliates">Whether it strikes back at once when it is struck.</param>
/// <param name="IsKnown">Whether it has ever made a warhead, which nobody can hide from the world.</param>
/// <param name="Shock">How much strikes have shaken its will to go on, from 0 to <see cref="MostShock"/> percent of a surrender.</param>
public readonly record struct NuclearForce(
    CountryId Country, int Percent = 0, bool HasPlants = false, long Work = 0, int Warheads = 0, bool Retaliates = true, bool IsKnown = false, int Shock = 0)
{
    /// <summary>The largest share of the work that can go into the programme.</summary>
    public const int MostPercent = 20;

    /// <summary>Most warheads that one order can send.</summary>
    public const int MostPerStrike = 20;

    /// <summary>However hard a country is struck, that alone does not make it give up.</summary>
    public const int MostShock = 60;

    /// <summary>More warheads than any country can keep.</summary>
    public const int MostWarheads = 100_000;
}

/// <summary>Radioactive contamination of a province.</summary>
/// <param name="Province">The province.</param>
/// <param name="Permille">How heavy it is, from 0 to <see cref="Full"/>.</param>
public readonly record struct ProvinceFallout(ProvinceId Province, int Permille)
{
    /// <summary>It cannot get any worse than this.</summary>
    public const int Full = 1000;
}

/// <summary>Everything about nuclear weapons in the middle of a game.</summary>
/// <param name="Forces">Countries that have anything to do with them, sorted by country.</param>
/// <param name="Fallout">Contaminated provinces, sorted by province.</param>
/// <param name="Soot">Soot of burning cities high above the clouds, in thousandths from 0 to <see cref="FullSoot"/>. It dims the sun all over the world.</param>
public sealed record NuclearSnapshot(IReadOnlyList<NuclearForce> Forces, IReadOnlyList<ProvinceFallout> Fallout, int Soot)
{
    /// <summary>With so much soot hardly anything grows any more.</summary>
    public const int FullSoot = 1_000_000;
}

/// <summary>Nuclear weapons of a country, ready for display.</summary>
/// <param name="Force">What it has.</param>
/// <param name="CanBuild">Whether it knows how to make them and is allowed to.</param>
/// <param name="Yield">Power of its warheads in percent of the first ones.</param>
/// <param name="HasMissiles">Whether it reaches every place in the world.</param>
/// <param name="SecondStrike">Percent of its warheads that no enemy can find.</param>
/// <param name="Interception">Percent of incoming missiles that it shoots down.</param>
/// <param name="WorkPerDay">What the programme gets now, in thousandths of a factory day.</param>
/// <param name="Upkeep">What the ready warheads need per day.</param>
/// <param name="Needed">What the plants or the next warhead take in total.</param>
public sealed record NuclearInfo(
    NuclearForce Force, bool CanBuild, int Yield, bool HasMissiles, int SecondStrike, int Interception, long WorkPerDay, long Upkeep, long Needed);

/// <summary>What protects a country from an attack by another one.</summary>
/// <param name="Warheads">Warheads that would probably strike the attacker, of the country and of everyone who would help it.</param>
/// <param name="Protectors">Whose warheads these are, sorted by ID.</param>
public sealed record DeterrenceInfo(int Warheads, IReadOnlyList<CountryId> Protectors);
