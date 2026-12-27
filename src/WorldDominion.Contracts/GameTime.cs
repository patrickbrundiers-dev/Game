using System.Globalization;

namespace WorldDominion.Contracts;

/// <summary>
/// A point in game time, counted in whole hours since 1933-02-01 00:00.
/// The hour count is the stable value to persist; the calendar date is derived from it.
/// </summary>
public readonly record struct GameTime : IComparable<GameTime>
{
    private static readonly DateTime Epoch = new(1933, 2, 1, 0, 0, 0, DateTimeKind.Unspecified);
    // The campaign has no planned end. This is where the calendar itself ends.
    private static readonly DateTime LastHour = new(9999, 12, 31, 23, 0, 0, DateTimeKind.Unspecified);

    /// <summary>First hour of the campaign, 1933-02-01 00:00.</summary>
    public static readonly GameTime Start = new(0);

    /// <summary>Last hour that can be counted, 9999-12-31 23:00. The campaign itself is open-ended.</summary>
    public static readonly GameTime End = new((long)(LastHour - Epoch).TotalHours);

    /// <summary>Creates a game time from its hour count.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value lies outside the campaign.</exception>
    public GameTime(long hoursSinceStart)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(hoursSinceStart);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(hoursSinceStart, (long)(LastHour - Epoch).TotalHours);
        HoursSinceStart = hoursSinceStart;
    }

    /// <summary>Converts a calendar date and hour. Minutes and smaller units are not allowed.</summary>
    public static GameTime FromDateTime(DateTime value)
    {
        var hours = value - Epoch;
        return hours.Ticks % TimeSpan.TicksPerHour == 0
            ? new GameTime(hours.Ticks / TimeSpan.TicksPerHour)
            : throw new ArgumentException("Game time has a resolution of one hour.", nameof(value));
    }

    /// <summary>Hours since 1933-02-01 00:00.</summary>
    public long HoursSinceStart { get; }

    /// <summary>The calendar date and hour. It has no time zone.</summary>
    public DateTime ToDateTime() => Epoch.AddHours(HoursSinceStart);

    /// <inheritdoc />
    public int CompareTo(GameTime other) => HoursSinceStart.CompareTo(other.HoursSinceStart);

    /// <summary>Whether <paramref name="left"/> is earlier.</summary>
    public static bool operator <(GameTime left, GameTime right) => left.CompareTo(right) < 0;

    /// <summary>Whether <paramref name="left"/> is later.</summary>
    public static bool operator >(GameTime left, GameTime right) => left.CompareTo(right) > 0;

    /// <summary>Whether <paramref name="left"/> is earlier or equal.</summary>
    public static bool operator <=(GameTime left, GameTime right) => left.CompareTo(right) <= 0;

    /// <summary>Whether <paramref name="left"/> is later or equal.</summary>
    public static bool operator >=(GameTime left, GameTime right) => left.CompareTo(right) >= 0;

    /// <summary>ISO-like text such as <c>1933-02-01 00:00</c>, independent of the system culture.</summary>
    public override string ToString() =>
        ToDateTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
