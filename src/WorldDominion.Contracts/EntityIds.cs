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
