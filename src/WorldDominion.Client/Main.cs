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
    private const string QuickSaveName = "Schnellspeicherung";
    private const double MessageSeconds = 5;

    private readonly HashSet<DivisionId> _selected = [];
    private ILoggerFactory? _loggerFactory;
    private ILogger _logger = null!;
    private SqliteSaveGameStore _saves = null!;
    private GameSession? _session;
    private bool _isRunning;
    private double _messageLeft;
    private MapView _map = null!;
    private MapLabels _labels = null!;
    private UnitLayer _units = null!;
    private InfoPanel _info = null!;
    private TimeBar _timeBar = null!;
    private UnitPanel _unitPanel = null!;
    private GameMenu _menu = null!;
    private Label _message = null!;

    public override void _Ready()
    {
        _loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(new GodotLoggerProvider()));
        _logger = _loggerFactory.CreateLogger<Main>();
        _map = GetNode<MapView>("Map");
        _labels = GetNode<MapLabels>("LabelLayer/Labels");
        _units = GetNode<UnitLayer>("LabelLayer/Units");
        _info = GetNode<InfoPanel>("Hud/Info");
        _timeBar = GetNode<TimeBar>("Hud/TopBar");
        _unitPanel = GetNode<UnitPanel>("Hud/Selection");
        _menu = GetNode<GameMenu>("Hud/Menu");
        _message = GetNode<Label>("Hud/Message");
        _saves = new SqliteSaveGameStore(
            ProjectSettings.GlobalizePath("user://saves"), _loggerFactory.CreateLogger<SqliteSaveGameStore>());
        var exitCode = 0;
        try
        {
            ShowSession(StartSession(_loggerFactory));
            _map.Camera.ShowArea(Area(-12, 72, 45, 34));
            ConnectControls();
            OpenMenu();
            if (OS.GetCmdlineUserArgs().Contains(SmokeTestArgument))
            {
                RunSmokeTest();
            }
        }
#pragma warning disable CA1031 // Last line of defence: the player must see the error.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogStartFailed(_logger, exception);
            var error = GetNode<Label>("Hud/Error");
            error.Text = $"Start fehlgeschlagen:\n{exception.Message}";
            error.Show();
            _menu.Hide();
            SetProcess(false);
            exitCode = 1;
        }

        if (OS.GetCmdlineUserArgs().Contains(SmokeTestArgument))
        {
            GetTree().Quit(exitCode);
        }
    }

    public override void _Process(double delta)
    {
        _messageLeft -= delta;
        _message.Visible = _messageLeft > 0;
        if (_session is null || _menu.Visible || _session.Update(TimeSpan.FromSeconds(delta)) == 0)
        {
            return;
        }

        foreach (var arrival in _session.TakeEvents().OfType<DivisionArrived>())
        {
            var division = _session.Divisions.First(division => division.Id == arrival.Division);
            if (division.Owner == _session.Player)
            {
                ShowMessage($"{division.Name} ist in {_session.GetProvince(arrival.Province).Definition.Name} angekommen.");
            }
        }

        RefreshGame();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key || !_isRunning)
        {
            return;
        }

        if (key.Keycode == Key.Escape)
        {
            ToggleMenu();
        }
        else if (_menu.Visible)
        {
            return;
        }
        else if (key.Keycode == Key.Space)
        {
            TogglePause();
        }
        else if (key.Keycode is >= Key.Key1 and < Key.Key1 + 5)
        {
            SetSpeed((int)(key.Keycode - Key.Key1) + 1);
        }
        else if (key.Keycode == Key.F5)
        {
            Save(QuickSaveName);
        }
        else if (key.Keycode == Key.F9)
        {
            Load(QuickSaveName);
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

    private void ConnectControls()
    {
        _map.Clicked += OnMapClicked;
        _timeBar.PauseToggled += TogglePause;
        _timeBar.SpeedChosen += SetSpeed;
        _timeBar.MenuOpened += ToggleMenu;
        _unitPanel.StopPressed += () => Order(division => new StopDivision(_session!.Player, division));
        _menu.CountryChosen += country =>
        {
            BeginGame(_session!.StartNew(country));
            var capital = _session.GetCountry(country).Definition.Capital;
            _map.Camera.ShowArea(Area(
                capital.Longitude - 14, capital.Latitude + 7, capital.Longitude + 14, capital.Latitude - 7));
        };
        _menu.SaveRequested += Save;
        _menu.LoadRequested += Load;
        _menu.QuitRequested += () => GetTree().Quit();
    }

    private void ShowSession(GameSession session)
    {
        _session = session;
        _selected.Clear();
        _map.ShowSession(session);
        _labels.ShowSession(session, _map.Camera);
        _units.ShowSession(session, _map.Camera, _labels.Anchors);
        _info.Hide();
        RefreshGame();
    }

    private void BeginGame(GameSession session)
    {
        ShowSession(session);
        _isRunning = true;
        _menu.Hide();
    }

    private void RefreshGame()
    {
        _units.Refresh(_selected);
        _timeBar.Refresh(_session!);
        _unitPanel.Refresh(_session!, [.. _session!.Divisions.Where(division => _selected.Contains(division.Id))]);
    }

    private void OnMapClicked(MapClick click)
    {
        if (_menu.Visible)
        {
            return;
        }

        if (click.IsOrder)
        {
            if (click.Province is { } target)
            {
                Order(division => new MoveDivision(_session!.Player, division, target));
            }

            return;
        }

        var divisions = _units.FindAt(click.Position);
        if (!click.Extends)
        {
            _selected.Clear();
        }

        _selected.UnionWith(divisions.Select(division => division.Id));
        SelectProvince(divisions.Count > 0 ? null : click.Province);
        RefreshGame();
    }

    /// <summary>Gives the same order to all selected divisions and reports the first refusal.</summary>
    private void Order(Func<DivisionId, GameCommand> createCommand)
    {
        var results = _selected.Order().Select(division => _session!.Execute(createCommand(division))).ToArray();
        var refusal = results.FirstOrDefault(result => result != CommandResult.Accepted);
        if (refusal != CommandResult.Accepted)
        {
            ShowMessage(refusal switch
            {
                CommandResult.NotYourDivision => "Diese Division gehört dir nicht.",
                CommandResult.NoAccess => "Deine Truppen dürfen diese Provinz nicht betreten.",
                CommandResult.NoPath => "Dorthin führt kein Weg über Land.",
                _ => "Der Befehl ist nicht möglich.",
            });
        }

        RefreshGame();
    }

    private void TogglePause()
    {
        if (_isRunning && !_menu.Visible)
        {
            _session!.Clock.SetPaused(!_session.Clock.IsPaused);
            _timeBar.Refresh(_session);
        }
    }

    private void SetSpeed(int speed)
    {
        _session!.Clock.SetSpeed(speed);
        _timeBar.Refresh(_session);
    }

    private void ToggleMenu()
    {
        if (!_menu.Visible)
        {
            OpenMenu();
        }
        else if (_isRunning)
        {
            _menu.Hide();
        }
    }

    private void OpenMenu(string message = "") =>
        _menu.Open(_session!.Countries.Where(country => country.Playable), _saves.List(), _isRunning, message);

    private void Save(string name)
    {
        if (!SaveGameName.IsValid(name))
        {
            OpenMenu("Bitte einen Namen aus Buchstaben, Ziffern und Leerzeichen eingeben.");
            return;
        }

        try
        {
            _saves.Save(name, _session!.CreateSnapshot());
            _menu.Hide();
            ShowMessage($"Gespeichert als „{name}“.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            LogSaveFailed(_logger, exception);
            OpenMenu($"Speichern fehlgeschlagen: {exception.Message}");
        }
    }

    private void Load(string name)
    {
        try
        {
            BeginGame(_session!.Continue(_saves.Load(name)));
            ShowMessage($"„{name}“ geladen.");
        }
        catch (Exception exception) when (exception is SaveGameException or IOException or UnauthorizedAccessException)
        {
            LogLoadFailed(_logger, exception);
            OpenMenu($"Laden fehlgeschlagen: {exception.Message}");
        }
    }

    private void ShowMessage(string text)
    {
        _message.Text = text;
        _messageLeft = MessageSeconds;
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

    /// <summary>Plays two days, saves and loads. This proves that the exported game can write and read its files.</summary>
    private void RunSmokeTest()
    {
        const string Name = "smoke-test";
        BeginGame(_session!.StartNew(_session.Countries.First(country => country.Playable).Id));
        _session.Clock.SetPaused(false);
        for (var i = 0; i < 48; i++)
        {
            _session.Update(TimeSpan.FromSeconds(0.2));
        }

        var time = _session.CurrentTime;
        _saves.Save(Name, _session.CreateSnapshot());
        BeginGame(_session.Continue(_saves.Load(Name)));
        if (time == GameTime.Start || _session.CurrentTime != time)
        {
            throw new InvalidOperationException($"The loaded game shows {_session.CurrentTime} instead of {time}.");
        }
    }

    [LoggerMessage(EventId = 3000, Level = LogLevel.Critical, Message = "The client could not start.")]
    private static partial void LogStartFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 3001, Level = LogLevel.Error, Message = "Saving failed.")]
    private static partial void LogSaveFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 3002, Level = LogLevel.Error, Message = "Loading failed.")]
    private static partial void LogLoadFailed(ILogger logger, Exception exception);
}
