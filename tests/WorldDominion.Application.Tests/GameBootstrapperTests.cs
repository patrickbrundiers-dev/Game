using Microsoft.Extensions.Logging;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Application.Tests;

public class GameBootstrapperTests
{
    private readonly ListLogger _logger = new();

    [Fact]
    public void Start_opens_a_session_for_the_scenario()
    {
        var store = new FakeStore();
        var bootstrapper = new GameBootstrapper(new FakeDatabase(() => 7), store, _logger);

        var session = bootstrapper.Start(Stream.Null, TestContext.Current.CancellationToken);

        Assert.True(store.Imported);
        Assert.Equal(7, session.SchemaVersion);
        Assert.Equal(GameTime.Start, session.CurrentTime);
        Assert.Equal(LogLevel.Information, Assert.Single(_logger.Entries).Level);
    }

    [Fact]
    public void Session_answers_questions_about_the_map()
    {
        var session = new GameBootstrapper(new FakeDatabase(() => 1), new FakeStore(), _logger)
            .Start(Stream.Null, TestContext.Current.CancellationToken);

        var province = session.FindProvince(new GeoPoint(7_000, 7_000));

        Assert.Equal(TestWorld.C, province);
        Assert.Equal(TestWorld.Blue, session.GetProvince(TestWorld.C).Owner);
        var blue = session.GetCountry(TestWorld.Blue);
        Assert.Equal((2, 1010L), (blue.ProvinceCount, blue.AreaSquareKilometres));
        Assert.NotEmpty(session.GetBorders());
    }

    [Fact]
    public void Database_errors_are_logged_and_rethrown()
    {
        var failure = new InvalidOperationException("broken");
        var bootstrapper = new GameBootstrapper(new FakeDatabase(() => throw failure), new FakeStore(), _logger);

        var thrown = Assert.Throws<InvalidOperationException>(
            () => bootstrapper.Start(Stream.Null, TestContext.Current.CancellationToken));

        Assert.Same(failure, thrown);
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Critical, entry.Level);
        Assert.Same(failure, entry.Exception);
    }

    private sealed class FakeStore : IWorldDataStore
    {
        public bool Imported { get; private set; }

        public bool ImportIfChanged(Stream scenario, CancellationToken cancellationToken = default) => Imported = true;

        public WorldData Load() => TestWorld.Create();
    }

    private sealed class FakeDatabase(Func<int> initialize) : IDatabaseInitializer
    {
        public int Initialize(CancellationToken cancellationToken = default) => initialize();
    }

    private sealed class ListLogger : ILogger<GameBootstrapper>
    {
        public List<(LogLevel Level, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, exception));
    }
}
