using Microsoft.Extensions.Logging;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Application.Tests;

public class GameBootstrapperTests
{
    private readonly ListLogger _logger = new();

    [Fact]
    public void Start_reports_schema_version_and_start_date()
    {
        var bootstrapper = new GameBootstrapper(new FakeDatabase(() => 7), _logger);

        var report = bootstrapper.Start(TestContext.Current.CancellationToken);

        Assert.Equal(new StartupReport(7, GameTime.Start), report);
        Assert.Equal(LogLevel.Information, Assert.Single(_logger.Entries).Level);
    }

    [Fact]
    public void Database_errors_are_logged_and_rethrown()
    {
        var failure = new InvalidOperationException("broken");
        var bootstrapper = new GameBootstrapper(new FakeDatabase(() => throw failure), _logger);

        var thrown = Assert.Throws<InvalidOperationException>(
            () => bootstrapper.Start(TestContext.Current.CancellationToken));

        Assert.Same(failure, thrown);
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Critical, entry.Level);
        Assert.Same(failure, entry.Exception);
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
