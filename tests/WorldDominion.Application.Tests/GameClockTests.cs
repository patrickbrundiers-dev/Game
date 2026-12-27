using WorldDominion.Application;

namespace WorldDominion.Application.Tests;

public class GameClockTests
{
    private readonly GameClock _clock = new();

    [Fact]
    public void Time_stands_still_until_the_player_starts_it()
    {
        Assert.True(_clock.IsPaused);
        Assert.Equal(0, _clock.Advance(TimeSpan.FromHours(1)));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 6)]
    [InlineData(3, 24)]
    [InlineData(4, 72)]
    [InlineData(5, 168)]
    public void Speed_does_not_depend_on_the_frame_rate(int speed, int hoursPerSecond)
    {
        foreach (var frames in new[] { 30, 60, 144 })
        {
            var clock = new GameClock();
            clock.SetSpeed(speed);
            clock.SetPaused(false);

            var hours = Enumerable.Range(0, frames * 10).Sum(_ => clock.Advance(TimeSpan.FromSeconds(1.0 / frames)));

            Assert.InRange(hours, (hoursPerSecond * 10) - 1, hoursPerSecond * 10);
        }
    }

    [Fact]
    public void Long_interruptions_are_not_made_up_for()
    {
        _clock.SetPaused(false);

        Assert.Equal(GameClock.MaxHoursPerUpdate, _clock.Advance(TimeSpan.FromHours(1)));
        Assert.Equal(0, _clock.Advance(TimeSpan.Zero));
    }

    [Fact]
    public void Wrong_values_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _clock.SetSpeed(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => _clock.SetSpeed(GameClock.SpeedCount + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => _clock.Advance(TimeSpan.FromSeconds(-1)));
    }
}
