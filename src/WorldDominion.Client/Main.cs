using Godot;
using Microsoft.Extensions.Logging;
using WorldDominion.Application;
using WorldDominion.Application.Map;
using WorldDominion.Client.Map;
using WorldDominion.Client.Ui;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Persistence;

namespace WorldDominion.Client;

/// <summary>
/// Composition root of the game. It wires the modules together and connects the map with the panels.
/// Run with <c>-- --smoke-test</c> to quit after startup with exit code 0 (success) or 1 (failure).
/// </summary>
public partial class Main : Node
{
    private const string SmokeTestArgument = "--smoke-test";
    private const string ScenarioPath = "res://scenarios/world-1936.json";

    private ILoggerFactory? _loggerFactory;
    private GameSession? _session;
    private MapView _map = null!;
    private InfoPanel _info = null!;

    public override void _Ready()
    {
        _loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(new GodotLoggerProvider()));
        _map = GetNode<MapView>("Map");
        _info = GetNode<InfoPanel>("Hud/Info");
        var logger = _loggerFactory.CreateLogger<Main>();
        var exitCode = 0;
        try
        {
            _session = StartSession(_loggerFactory);
            _map.ShowSession(_session);
            _map.ProvinceClicked += SelectProvince;
            GetNode<MapLabels>("LabelLayer/Labels").ShowSession(_session, _map.Camera);
            _map.Camera.ShowArea(Area(-12, 72, 45, 34));
            GetNode<Label>("Hud/TopBar/Status").Text =
                $"{_session.ScenarioName}   |   {_session.CurrentTime.ToDateTime():dd.MM.yyyy HH:mm}";
        }
#pragma warning disable CA1031 // Last line of defence: the player must see the error.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogStartFailed(logger, exception);
            var error = GetNode<Label>("Hud/Error");
            error.Text = $"Start fehlgeschlagen:\n{exception.Message}";
            error.Show();
            exitCode = 1;
        }

        if (OS.GetCmdlineUserArgs().Contains(SmokeTestArgument))
        {
            GetTree().Quit(exitCode);
        }
    }

    public override void _ExitTree() => _loggerFactory?.Dispose();

    private static GameSession StartSession(ILoggerFactory loggers)
    {
        var databasePath = ProjectSettings.GlobalizePath("user://world-dominion.db");
        var bootstrapper = new GameBootstrapper(
            new SqliteDatabaseInitializer(databasePath, loggers.CreateLogger<SqliteDatabaseInitializer>()),
            new SqliteWorldDataStore(databasePath, loggers.CreateLogger<SqliteWorldDataStore>()),
            loggers.CreateLogger<GameBootstrapper>());
        var bytes = Godot.FileAccess.GetFileAsBytes(ScenarioPath);
        if (bytes.Length == 0)
        {
            throw new FileNotFoundException($"{ScenarioPath}: {Godot.FileAccess.GetOpenError()}");
        }

        using var scenario = new MemoryStream(bytes);
        return bootstrapper.Start(scenario);
    }

    private static Rect2 Area(double west, double north, double east, double south)
    {
        var (left, top) = MapProjection.Project(west, north);
        var (right, bottom) = MapProjection.Project(east, south);
        return new Rect2((float)left, (float)top, (float)(right - left), (float)(bottom - top));
    }

    private void SelectProvince(ProvinceId? id)
    {
        _map.Select(id);
        if (id is { } province)
        {
            var info = _session!.GetProvince(province);
            _info.ShowProvince(info, _session.GetCountry(info.Owner));
        }
        else
        {
            _info.Hide();
        }
    }

    [LoggerMessage(EventId = 3000, Level = LogLevel.Critical, Message = "The client could not start.")]
    private static partial void LogStartFailed(ILogger logger, Exception exception);
}
