using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Application.Tests;

public class GameSessionTests
{
    private readonly GameSession _session = new(1, TestWorld.Create());

    [Fact]
    public void New_games_are_independent_of_each_other()
    {
        var red = _session.StartNew(TestWorld.Red);
        var blue = _session.StartNew(TestWorld.Blue);
        red.Clock.SetPaused(false);

        Assert.Equal(6, red.Update(TimeSpan.FromSeconds(1)));

        Assert.Equal(TestWorld.Red, red.Player);
        Assert.Equal(TestWorld.Blue, blue.Player);
        Assert.Equal(GameTime.Start, blue.CurrentTime);
    }

    [Fact]
    public void Only_playable_countries_can_be_chosen()
    {
        var world = TestWorld.Create();
        var session = new GameSession(1, world with { Countries = [.. world.Countries.Select(country => country with { Playable = false })] });

        Assert.Throws<ArgumentException>(() => session.StartNew(TestWorld.Red));
    }

    [Fact]
    public void Saved_games_continue_and_unsuitable_ones_are_reported()
    {
        var game = _session.StartNew(TestWorld.Red);
        game.Clock.SetPaused(false);
        game.Update(TimeSpan.FromSeconds(1));
        var saved = game.CreateSnapshot();

        Assert.Equal(new GameTime(6), _session.Continue(saved).CurrentTime);
        Assert.Throws<SaveGameException>(() => _session.Continue(saved with { Player = new("country.x") }));
        var foreign = Assert.Throws<ForeignScenarioException>(() => _session.Continue(saved with { ScenarioId = "scenario.other" }));
        Assert.Equal("scenario.other", foreign.ScenarioId);
    }

    [Fact]
    public void Clock_stops_at_the_end_of_the_campaign()
    {
        var last = _session.CreateSnapshot() with { Time = new GameTime(GameTime.End.HoursSinceStart - 2) };
        var game = _session.Continue(last);
        game.Clock.SetPaused(false);

        Assert.Equal(2, game.Update(TimeSpan.FromSeconds(1)));

        Assert.True(game.Clock.IsPaused);
    }
}
