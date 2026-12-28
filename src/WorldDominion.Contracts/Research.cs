namespace WorldDominion.Contracts;

/// <summary>A field of research. Each one is a part of the technology tree.</summary>
public enum ResearchBranch
{
    /// <summary>Factories and construction.</summary>
    Industry,

    /// <summary>Raw materials and energy.</summary>
    Resources,

    /// <summary>Computers, communication and research itself.</summary>
    Electronics,

    /// <summary>Soldiers and their weapons.</summary>
    Infantry,

    /// <summary>Tanks and other fighting vehicles.</summary>
    Armor,

    /// <summary>Artillery, missiles and beam weapons.</summary>
    Weapons,

    /// <summary>Warships.</summary>
    Navy,

    /// <summary>Aircraft.</summary>
    Air,

    /// <summary>How troops are led and work together.</summary>
    Tactics,
}

/// <summary>What a technology improves.</summary>
public enum ResearchEffectKind
{
    /// <summary>Fighting power when attacking.</summary>
    Attack,

    /// <summary>Fighting power when defending, and protection against losses.</summary>
    Defense,

    /// <summary>Marching distance per day.</summary>
    Speed,

    /// <summary>Work of the factories.</summary>
    Industry,

    /// <summary>Yield of the deposits.</summary>
    Extraction,

    /// <summary>What factories cost. With 100 percent they cost half.</summary>
    Construction,

    /// <summary>Speed of research.</summary>
    Research,

    /// <summary>How fast troops find their order again when they do not fight.</summary>
    Recovery,

    /// <summary>Attacks in which at least two classes of land troops take part.</summary>
    CombinedArms,

    /// <summary>Attacks from several provinces, for every direction after the first one.</summary>
    Encirclement,

    /// <summary>Fighting power at sea, for every further squadron of the same country in the battle.</summary>
    Pack,

    /// <summary>Defence against more attackers than there are defenders.</summary>
    Outnumbered,

    /// <summary>Lets a country make nuclear weapons. The percentage is the power of the warheads compared with the first ones.</summary>
    Warheads,

    /// <summary>Missiles that carry them to every place in the world. Without them bombers have to do it.</summary>
    Missiles,

    /// <summary>Percent of the warheads that no enemy can find and destroy.</summary>
    SecondStrike,

    /// <summary>Percent of incoming missiles that are shot down.</summary>
    Interception,
}

/// <summary>What the kinds of improvements have in common.</summary>
public static class ResearchEffectKinds
{
    /// <summary>Whether an improvement can be meant for a single class of units.</summary>
    /// <param name="kind">The kind.</param>
    public static bool IsAboutUnits(this ResearchEffectKind kind) => kind <= ResearchEffectKind.Speed;

    /// <summary>Whether an improvement comes from the way troops are led.</summary>
    /// <param name="kind">The kind.</param>
    public static bool IsTactic(this ResearchEffectKind kind) => kind is >= ResearchEffectKind.Recovery and <= ResearchEffectKind.Outnumbered;

    /// <summary>Whether an improvement is about nuclear weapons.</summary>
    /// <param name="kind">The kind.</param>
    public static bool IsNuclear(this ResearchEffectKind kind) => kind >= ResearchEffectKind.Warheads;

    /// <summary>Whether only technologies bring an improvement, not events or parties.</summary>
    /// <param name="kind">The kind.</param>
    public static bool IsOnlyLearned(this ResearchEffectKind kind) => kind.IsTactic() || kind.IsNuclear();
}

/// <summary>An improvement. All improvements of the same kind are added up.</summary>
/// <param name="Kind">What improves.</param>
/// <param name="Units">Which units improve, or null for all of them.</param>
/// <param name="Percent">By how much, compared with the value without any technology.</param>
public sealed record ResearchEffect(ResearchEffectKind Kind, UnitClass? Units, int Percent);

/// <summary>Unchanging facts about a technology.</summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="Text">One sentence about it.</param>
/// <param name="Branch">The part of the tree it belongs to.</param>
/// <param name="Year">When its time comes. Whoever is earlier pays more.</param>
/// <param name="Cost">Research points it takes.</param>
/// <param name="Requires">Technologies that a country has to know before.</param>
/// <param name="Effects">What it improves. It can open the way to new unit types as well.</param>
/// <param name="Origins">The countries that developed it. It is cheaper for them, and their time may come earlier.</param>
/// <param name="IsNational">Whether only the countries that developed it can research it.</param>
public sealed record TechnologyDefinition(
    TechnologyId Id,
    string Name,
    string Text,
    ResearchBranch Branch,
    int Year,
    int Cost,
    IReadOnlyList<TechnologyId> Requires,
    IReadOnlyList<ResearchEffect> Effects,
    IReadOnlyList<TechnologyOrigin> Origins,
    bool IsNational = false);

/// <summary>A country that developed a technology on its own.</summary>
/// <param name="Country">The country.</param>
/// <param name="Year">When it had the technology.</param>
public readonly record struct TechnologyOrigin(CountryId Country, int Year);

/// <summary>What a country is able to do at the start, and where it is strong.</summary>
/// <param name="KnownUntil">It knows all technologies up to this year.</param>
/// <param name="Strengths">Branches in which it is faster than others.</param>
public sealed record ResearchProfile(int KnownUntil, IReadOnlyList<ResearchBranch> Strengths);

/// <summary>Research of a country, ready for display.</summary>
/// <param name="Output">Research points per day, in thousandths.</param>
/// <param name="IsAutomatic">Whether it chooses the next technology on its own when the queue is empty.</param>
/// <param name="Queue">What it works on, the current technology first.</param>
/// <param name="Technologies">All technologies in the order of the scenario.</param>
/// <param name="Bonuses">The sum of all improvements it has.</param>
public sealed record ResearchInfo(
    long Output,
    bool IsAutomatic,
    IReadOnlyList<TechnologyId> Queue,
    IReadOnlyList<TechnologyInfo> Technologies,
    IReadOnlyList<ResearchEffect> Bonuses);

/// <summary>What a country has of a technology.</summary>
/// <param name="Id">The technology.</param>
/// <param name="IsAvailable">Whether the country can research it at all. National technologies of others are closed.</param>
/// <param name="Year">When its time comes for this country.</param>
/// <param name="IsKnown">Whether it is finished.</param>
/// <param name="IsOpen">Whether everything it requires is known.</param>
/// <param name="ProgressPercent">How much is done, from 0 to 100.</param>
/// <param name="Price">Points that it takes in total for this country today, in thousandths.</param>
/// <param name="DaysLeft">Days until it is finished if all points went into it from now on.</param>
/// <param name="KnownBy">How many countries know it. The more there are, the cheaper it is.</param>
public sealed record TechnologyInfo(
    TechnologyId Id,
    bool IsAvailable,
    int Year,
    bool IsKnown,
    bool IsOpen,
    int ProgressPercent,
    long Price,
    int DaysLeft,
    int KnownBy);

/// <summary>The research of a country in the middle of a game.</summary>
/// <param name="Country">The country.</param>
/// <param name="IsAutomatic">See <see cref="ResearchInfo"/>.</param>
/// <param name="Known">All technologies it knows, sorted by ID.</param>
/// <param name="Progress">Technologies it has begun, sorted by ID.</param>
/// <param name="Queue">What it works on, the current technology first.</param>
public sealed record ResearchSnapshot(
    CountryId Country,
    bool IsAutomatic,
    IReadOnlyList<TechnologyId> Known,
    IReadOnlyList<TechnologyProgress> Progress,
    IReadOnlyList<TechnologyId> Queue);

/// <summary>A technology that is not finished.</summary>
/// <param name="Technology">The technology.</param>
/// <param name="Points">Thousandths of its cost that are done.</param>
public readonly record struct TechnologyProgress(TechnologyId Technology, long Points);
