namespace WorldDominion.Application;

/// <summary>Turns real time into game hours. This is the only place where the two meet.</summary>
public sealed class GameClock
{
    /// <summary>Most hours handed out at once. If the computer is too slow, the game slows down instead of freezing.</summary>
    public const int MaxHoursPerUpdate = 48;

    private static readonly int[] HoursPerSecond = [1, 6, 24, 72, 168];

    private double _pending;

    /// <summary>Number of speed levels.</summary>
    public static int SpeedCount => HoursPerSecond.Length;

    /// <summary>Whether time stands still. A new game begins paused.</summary>
    public bool IsPaused { get; private set; } = true;

    /// <summary>Speed level from 1 to <see cref="SpeedCount"/>.</summary>
    public int Speed { get; private set; } = 2;

    /// <summary>Stops time or lets it run.</summary>
    public void SetPaused(bool paused)
    {
        IsPaused = paused;
        _pending = 0;
    }

    /// <summary>Chooses a speed level.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such level.</exception>
    public void SetSpeed(int speed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(speed, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(speed, SpeedCount);
        Speed = speed;
    }

    /// <summary>Returns how many game hours are due after the given real time. Fractions are kept for the next call.</summary>
    public int Advance(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        if (IsPaused)
        {
            return 0;
        }

        _pending += elapsed.TotalSeconds * HoursPerSecond[Speed - 1];
        var hours = (int)Math.Min(_pending, MaxHoursPerUpdate);
        _pending = _pending >= MaxHoursPerUpdate ? 0 : _pending - hours;
        return hours;
    }
}
