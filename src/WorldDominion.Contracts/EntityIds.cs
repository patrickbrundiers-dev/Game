namespace WorldDominion.Contracts;

/// <summary>Stable ID of a country, for example <c>country.germany</c>. Independent of any display name.</summary>
public readonly record struct CountryId : IComparable<CountryId>
{
    /// <summary>Creates an ID from its stored text.</summary>
    /// <exception cref="ArgumentException">The text is not a valid country ID.</exception>
    public CountryId(string value) => Value = EntityIdFormat.Validate(value, "country.");

    /// <summary>The stored text.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public int CompareTo(CountryId other) => string.CompareOrdinal(Value, other.Value);

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <(CountryId left, CountryId right) => left.CompareTo(right) < 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >(CountryId left, CountryId right) => left.CompareTo(right) > 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <=(CountryId left, CountryId right) => left.CompareTo(right) <= 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >=(CountryId left, CountryId right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>Stable ID of a province, for example <c>province.de-by</c>. Independent of owner and display name.</summary>
public readonly record struct ProvinceId : IComparable<ProvinceId>
{
    /// <summary>Creates an ID from its stored text.</summary>
    /// <exception cref="ArgumentException">The text is not a valid province ID.</exception>
    public ProvinceId(string value) => Value = EntityIdFormat.Validate(value, "province.");

    /// <summary>The stored text.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public int CompareTo(ProvinceId other) => string.CompareOrdinal(Value, other.Value);

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <(ProvinceId left, ProvinceId right) => left.CompareTo(right) < 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >(ProvinceId left, ProvinceId right) => left.CompareTo(right) > 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <=(ProvinceId left, ProvinceId right) => left.CompareTo(right) <= 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >=(ProvinceId left, ProvinceId right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>Stable ID of a sea zone, for example <c>sea.baltic</c>.</summary>
public readonly record struct SeaZoneId : IComparable<SeaZoneId>
{
    /// <summary>Creates an ID from its stored text.</summary>
    /// <exception cref="ArgumentException">The text is not a valid sea zone ID.</exception>
    public SeaZoneId(string value) => Value = EntityIdFormat.Validate(value, "sea.");

    /// <summary>The stored text.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public int CompareTo(SeaZoneId other) => string.CompareOrdinal(Value, other.Value);

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <(SeaZoneId left, SeaZoneId right) => left.CompareTo(right) < 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >(SeaZoneId left, SeaZoneId right) => left.CompareTo(right) > 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <=(SeaZoneId left, SeaZoneId right) => left.CompareTo(right) <= 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >=(SeaZoneId left, SeaZoneId right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>Where a division can be: in a province or in a sea zone.</summary>
public readonly record struct PlaceId : IComparable<PlaceId>
{
    private const string SeaPrefix = "sea.";

    /// <summary>Creates an ID from its stored text.</summary>
    /// <exception cref="ArgumentException">The text is neither a valid province ID nor a valid sea zone ID.</exception>
    public PlaceId(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = EntityIdFormat.Validate(value, value.StartsWith(SeaPrefix, StringComparison.Ordinal) ? SeaPrefix : "province.");
    }

    /// <summary>A province as a place.</summary>
    public PlaceId(ProvinceId province) => Value = province.Value;

    /// <summary>A sea zone as a place.</summary>
    public PlaceId(SeaZoneId zone) => Value = zone.Value;

    /// <summary>The stored text.</summary>
    public string Value { get; }

    /// <summary>Whether it is a sea zone.</summary>
    public bool IsSea => Value.StartsWith(SeaPrefix, StringComparison.Ordinal);

    /// <summary>The province, or null at sea.</summary>
    public ProvinceId? Province => IsSea ? null : new ProvinceId(Value);

    /// <summary>The sea zone, or null on land.</summary>
    public SeaZoneId? Zone => IsSea ? new SeaZoneId(Value) : null;

    /// <inheritdoc />
    public int CompareTo(PlaceId other) => string.CompareOrdinal(Value, other.Value);

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <(PlaceId left, PlaceId right) => left.CompareTo(right) < 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >(PlaceId left, PlaceId right) => left.CompareTo(right) > 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <=(PlaceId left, PlaceId right) => left.CompareTo(right) <= 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >=(PlaceId left, PlaceId right) => left.CompareTo(right) >= 0;

    /// <summary>Every province is a place.</summary>
    public static implicit operator PlaceId(ProvinceId province) => new(province);

    /// <summary>Every sea zone is a place.</summary>
    public static implicit operator PlaceId(SeaZoneId zone) => new(zone);

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>Stable ID of a unit type, for example <c>unit.infantry</c>.</summary>
public readonly record struct UnitTypeId : IComparable<UnitTypeId>
{
    /// <summary>Creates an ID from its stored text.</summary>
    /// <exception cref="ArgumentException">The text is not a valid unit type ID.</exception>
    public UnitTypeId(string value) => Value = EntityIdFormat.Validate(value, "unit.");

    /// <summary>The stored text.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public int CompareTo(UnitTypeId other) => string.CompareOrdinal(Value, other.Value);

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <(UnitTypeId left, UnitTypeId right) => left.CompareTo(right) < 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >(UnitTypeId left, UnitTypeId right) => left.CompareTo(right) > 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <=(UnitTypeId left, UnitTypeId right) => left.CompareTo(right) <= 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >=(UnitTypeId left, UnitTypeId right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>Stable ID of a good, for example <c>good.steel</c>.</summary>
public readonly record struct GoodId : IComparable<GoodId>
{
    /// <summary>Creates an ID from its stored text.</summary>
    /// <exception cref="ArgumentException">The text is not a valid good ID.</exception>
    public GoodId(string value) => Value = EntityIdFormat.Validate(value, "good.");

    /// <summary>The stored text.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public int CompareTo(GoodId other) => string.CompareOrdinal(Value, other.Value);

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <(GoodId left, GoodId right) => left.CompareTo(right) < 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >(GoodId left, GoodId right) => left.CompareTo(right) > 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <=(GoodId left, GoodId right) => left.CompareTo(right) <= 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >=(GoodId left, GoodId right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>Stable ID of a population region, for example <c>population.jpn</c>.</summary>
public readonly record struct PopulationRegionId : IComparable<PopulationRegionId>
{
    /// <summary>Creates an ID from its stored text.</summary>
    /// <exception cref="ArgumentException">The text is not a valid population region ID.</exception>
    public PopulationRegionId(string value) => Value = EntityIdFormat.Validate(value, "population.");

    /// <summary>The stored text.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public int CompareTo(PopulationRegionId other) => string.CompareOrdinal(Value, other.Value);

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <(PopulationRegionId left, PopulationRegionId right) => left.CompareTo(right) < 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >(PopulationRegionId left, PopulationRegionId right) => left.CompareTo(right) > 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <=(PopulationRegionId left, PopulationRegionId right) => left.CompareTo(right) <= 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >=(PopulationRegionId left, PopulationRegionId right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>Stable ID of a technology, for example <c>tech.laser</c>.</summary>
public readonly record struct TechnologyId : IComparable<TechnologyId>
{
    /// <summary>Creates an ID from its stored text.</summary>
    /// <exception cref="ArgumentException">The text is not a valid technology ID.</exception>
    public TechnologyId(string value) => Value = EntityIdFormat.Validate(value, "tech.");

    /// <summary>The stored text.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public int CompareTo(TechnologyId other) => string.CompareOrdinal(Value, other.Value);

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <(TechnologyId left, TechnologyId right) => left.CompareTo(right) < 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >(TechnologyId left, TechnologyId right) => left.CompareTo(right) > 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <=(TechnologyId left, TechnologyId right) => left.CompareTo(right) <= 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >=(TechnologyId left, TechnologyId right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>Number of a division. Numbers are given out in ascending order and never reused.</summary>
/// <param name="Value">The stored number, starting at 1.</param>
public readonly record struct DivisionId(int Value) : IComparable<DivisionId>
{
    /// <inheritdoc />
    public int CompareTo(DivisionId other) => Value.CompareTo(other.Value);

    /// <summary>Compares the numbers.</summary>
    public static bool operator <(DivisionId left, DivisionId right) => left.CompareTo(right) < 0;

    /// <summary>Compares the numbers.</summary>
    public static bool operator >(DivisionId left, DivisionId right) => left.CompareTo(right) > 0;

    /// <summary>Compares the numbers.</summary>
    public static bool operator <=(DivisionId left, DivisionId right) => left.CompareTo(right) <= 0;

    /// <summary>Compares the numbers.</summary>
    public static bool operator >=(DivisionId left, DivisionId right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Number of an army group. Numbers are given out in ascending order and never reused.</summary>
/// <param name="Value">The stored number, starting at 1.</param>
public readonly record struct ArmyGroupId(int Value) : IComparable<ArmyGroupId>
{
    /// <inheritdoc />
    public int CompareTo(ArmyGroupId other) => Value.CompareTo(other.Value);

    /// <summary>Compares the numbers.</summary>
    public static bool operator <(ArmyGroupId left, ArmyGroupId right) => left.CompareTo(right) < 0;

    /// <summary>Compares the numbers.</summary>
    public static bool operator >(ArmyGroupId left, ArmyGroupId right) => left.CompareTo(right) > 0;

    /// <summary>Compares the numbers.</summary>
    public static bool operator <=(ArmyGroupId left, ArmyGroupId right) => left.CompareTo(right) <= 0;

    /// <summary>Compares the numbers.</summary>
    public static bool operator >=(ArmyGroupId left, ArmyGroupId right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

internal static class EntityIdFormat
{
    public static string Validate(string value, string prefix)
    {
        ArgumentNullException.ThrowIfNull(value);
        var valid = value.Length > prefix.Length
            && value.StartsWith(prefix, StringComparison.Ordinal)
            && value.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '-');
        return valid
            ? value
            : throw new ArgumentException($"'{value}' is not a valid ID of the form '{prefix}name'.", nameof(value));
    }
}

/// <summary>Stable ID of a terrain, for example <c>terrain.mountains</c>.</summary>
public readonly record struct TerrainId : IComparable<TerrainId>
{
    /// <summary>Creates an ID from its stored text.</summary>
    /// <exception cref="ArgumentException">The text is not a valid terrain ID.</exception>
    public TerrainId(string value) => Value = EntityIdFormat.Validate(value, "terrain.");

    /// <summary>The stored text.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public int CompareTo(TerrainId other) => string.CompareOrdinal(Value, other.Value);

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <(TerrainId left, TerrainId right) => left.CompareTo(right) < 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >(TerrainId left, TerrainId right) => left.CompareTo(right) > 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <=(TerrainId left, TerrainId right) => left.CompareTo(right) <= 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >=(TerrainId left, TerrainId right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>Stable ID of an event, for example <c>event.harbour-strike</c>.</summary>
public readonly record struct WorldEventId : IComparable<WorldEventId>
{
    /// <summary>Creates an ID from its stored text.</summary>
    /// <exception cref="ArgumentException">The text is not a valid event ID.</exception>
    public WorldEventId(string value) => Value = EntityIdFormat.Validate(value, "event.");

    /// <summary>The stored text.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public int CompareTo(WorldEventId other) => string.CompareOrdinal(Value, other.Value);

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <(WorldEventId left, WorldEventId right) => left.CompareTo(right) < 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >(WorldEventId left, WorldEventId right) => left.CompareTo(right) > 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <=(WorldEventId left, WorldEventId right) => left.CompareTo(right) <= 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >=(WorldEventId left, WorldEventId right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>Stable ID of a political movement, for example <c>party.liberals</c>.</summary>
public readonly record struct PartyId : IComparable<PartyId>
{
    /// <summary>Creates an ID from its stored text.</summary>
    /// <exception cref="ArgumentException">The text is not a valid party ID.</exception>
    public PartyId(string value) => Value = EntityIdFormat.Validate(value, "party.");

    /// <summary>The stored text.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public int CompareTo(PartyId other) => string.CompareOrdinal(Value, other.Value);

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <(PartyId left, PartyId right) => left.CompareTo(right) < 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >(PartyId left, PartyId right) => left.CompareTo(right) > 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator <=(PartyId left, PartyId right) => left.CompareTo(right) <= 0;

    /// <summary>Ordinal comparison of the stored texts.</summary>
    public static bool operator >=(PartyId left, PartyId right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => Value;
}
