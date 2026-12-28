namespace WorldDominion.Contracts;

/// <summary>A country that does not exist at the start, because its homeland is a colony of others.</summary>
/// <param name="Country">The country that can come into being.</param>
/// <param name="From">When the movement for independence begins to grow.</param>
/// <param name="Until">When it would be so strong that a usual colonial power lets the country go.</param>
/// <param name="Provinces">Its homeland, sorted. The province of its capital is among them.</param>
public sealed record ColonyDefinition(CountryId Country, GameTime From, GameTime Until, IReadOnlyList<ProvinceId> Provinces);

/// <summary>A country that depends on another one at the start.</summary>
/// <param name="Subject">The dependent country.</param>
/// <param name="Overlord">The country on which it depends.</param>
/// <param name="Autonomy">See <see cref="Dependency"/>.</param>
public sealed record DependencyDefinition(CountryId Subject, CountryId Overlord, int Autonomy);

/// <summary>
/// A country that depends on another one. Both are allies. The dependent country pays a part of its taxes, follows into every war of
/// the other one and has no foreign policy of its own.
/// </summary>
/// <param name="Subject">The dependent country.</param>
/// <param name="Overlord">The country on which it depends.</param>
/// <param name="Since">When it began.</param>
/// <param name="Autonomy">How much it decides itself, from 0 to <see cref="Full"/>.</param>
public readonly record struct Dependency(CountryId Subject, CountryId Overlord, GameTime Since, int Autonomy)
{
    /// <summary>With so much autonomy the country is free.</summary>
    public const int Full = 1000;

    /// <summary>From here on it can break free by itself.</summary>
    public const int Breakable = 500;

    /// <summary>Share of the taxes that a country without any autonomy pays.</summary>
    public const int MostTribute = 25;

    /// <summary>Share of its taxes that the country pays now, in percent.</summary>
    public int TributePercent => MostTribute * (Full - Autonomy) / Full;
}

/// <summary>A country that came into being during the game.</summary>
/// <param name="Country">The country.</param>
/// <param name="Since">When it became independent for the first time.</param>
public readonly record struct FoundedCountry(CountryId Country, GameTime Since);

/// <summary>Why a country does not depend on another one any more.</summary>
public enum DependencyEnd
{
    /// <summary>It gained more and more autonomy.</summary>
    Grown,

    /// <summary>The other country let it go.</summary>
    Released,

    /// <summary>It broke free against the will of the other country.</summary>
    Broken,

    /// <summary>One of the two gave up in a war.</summary>
    Fallen,
}
