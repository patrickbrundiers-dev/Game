using Microsoft.Extensions.Logging;
using WorldDominion.Contracts;

namespace WorldDominion.Application;

/// <summary>Starts the game: prepares the database, imports the scenario if needed, then creates the session.</summary>
public sealed partial class GameBootstrapper(
    IDatabaseInitializer database,
    IWorldDataStore worldData,
    ILogger<GameBootstrapper> logger)
{
    /// <summary>Runs the startup sequence. Errors are logged and rethrown to the caller.</summary>
    /// <param name="scenario">The scenario file.</param>
    /// <param name="cancellationToken">Stops the startup.</param>
    public GameSession Start(Stream scenario, CancellationToken cancellationToken = default)
    {
        try
        {
            var schemaVersion = database.Initialize(cancellationToken);
            var imported = worldData.ImportIfChanged(scenario, cancellationToken);
            var session = new GameSession(schemaVersion, worldData.Load());
            LogStarted(schemaVersion, session.ScenarioName, imported, session.CurrentTime);
            return session;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogStartFailed(exception);
            throw;
        }
    }

    [LoggerMessage(EventId = 1000, Level = LogLevel.Information,
        Message = "Game started. SchemaVersion={SchemaVersion} Scenario={Scenario} Imported={Imported} GameTime={GameTime}")]
    private partial void LogStarted(int schemaVersion, string scenario, bool imported, GameTime gameTime);

    [LoggerMessage(EventId = 1001, Level = LogLevel.Critical, Message = "Game start failed.")]
    private partial void LogStartFailed(Exception exception);
}
