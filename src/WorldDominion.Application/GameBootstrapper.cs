using Microsoft.Extensions.Logging;
using WorldDominion.Contracts;
using WorldDominion.Simulation;

namespace WorldDominion.Application;

/// <summary>What the presentation layer needs to know once the game has started.</summary>
/// <param name="SchemaVersion">Version of the database schema in use.</param>
/// <param name="CurrentTime">Current game time.</param>
public sealed record StartupReport(int SchemaVersion, GameTime CurrentTime);

/// <summary>Starts the game: prepares the database, then creates the simulation.</summary>
public sealed partial class GameBootstrapper(IDatabaseInitializer database, ILogger<GameBootstrapper> logger)
{
    /// <summary>Runs the startup sequence. Errors are logged and rethrown to the caller.</summary>
    public StartupReport Start(CancellationToken cancellationToken = default)
    {
        try
        {
            var schemaVersion = database.Initialize(cancellationToken);
            var engine = new SimulationEngine(GameTime.Start, []);
            LogStarted(schemaVersion, engine.CurrentTime);
            return new StartupReport(schemaVersion, engine.CurrentTime);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogStartFailed(exception);
            throw;
        }
    }

    [LoggerMessage(EventId = 1000, Level = LogLevel.Information,
        Message = "Game started. SchemaVersion={SchemaVersion} GameTime={GameTime}")]
    private partial void LogStarted(int schemaVersion, GameTime gameTime);

    [LoggerMessage(EventId = 1001, Level = LogLevel.Critical, Message = "Game start failed.")]
    private partial void LogStartFailed(Exception exception);
}
