using Godot;
using Microsoft.Extensions.Logging;
using WorldDominion.Application;
using WorldDominion.Infrastructure.Persistence;

namespace WorldDominion.Client;

/// <summary>
/// Composition root of the game. It wires the modules together and shows the startup result.
/// Run with <c>-- --smoke-test</c> to quit after startup with exit code 0 (success) or 1 (failure).
/// </summary>
public partial class Main : Control
{
    private const string SmokeTestArgument = "--smoke-test";

    private ILoggerFactory? _loggerFactory;

    public override void _Ready()
    {
        _loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(new GodotLoggerProvider()));
        var status = GetNode<Label>("Status");
        var exitCode = 0;
        try
        {
            var database = new SqliteDatabaseInitializer(
                ProjectSettings.GlobalizePath("user://world-dominion.db"),
                _loggerFactory.CreateLogger<SqliteDatabaseInitializer>());
            var report = new GameBootstrapper(database, _loggerFactory.CreateLogger<GameBootstrapper>()).Start();
            status.Text = $"World Dominion\n{report.CurrentTime}\nDatenbankschema {report.SchemaVersion}";
        }
#pragma warning disable CA1031 // Last line of defence: the bootstrapper has logged the error, the player must see it.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            status.Text = $"Start fehlgeschlagen:\n{exception.Message}";
            exitCode = 1;
        }

        if (OS.GetCmdlineUserArgs().Contains(SmokeTestArgument))
        {
            GetTree().Quit(exitCode);
        }
    }

    public override void _ExitTree() => _loggerFactory?.Dispose();
}
