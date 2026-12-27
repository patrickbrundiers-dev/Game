using Godot;
using WorldDominion.Application;

namespace WorldDominion.Client.Ui;

/// <summary>Bar at the top: country, date, pause, speed and menu.</summary>
public partial class TimeBar : PanelContainer
{
    private static readonly string[] Weekdays =
        ["Sonntag", "Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag"];

    private readonly List<Button> _speeds = [];
    private Label _country = null!;
    private Label _date = null!;
    private Button _pause = null!;

    /// <summary>Raised when the player wants to stop or continue.</summary>
    public event Action? PauseToggled;

    /// <summary>Raised when the player chooses a speed from 1.</summary>
    public event Action<int>? SpeedChosen;

    /// <summary>Raised when the player opens the menu.</summary>
    public event Action? MenuOpened;

    public override void _Ready()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        AddChild(row);

        _country = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(_country);
        _date = new Label { CustomMinimumSize = new Vector2(250, 0), HorizontalAlignment = HorizontalAlignment.Right };
        row.AddChild(_date);
        _pause = AddButton(row, string.Empty, "Leertaste", () => PauseToggled?.Invoke());
        _pause.CustomMinimumSize = new Vector2(90, 0);
        for (var speed = 1; speed <= GameClock.SpeedCount; speed++)
        {
            var chosen = speed;
            var button = AddButton(row, $"{speed}", $"Geschwindigkeit {speed}, Taste {speed}", () => SpeedChosen?.Invoke(chosen));
            button.ToggleMode = true;
            _speeds.Add(button);
        }

        AddButton(row, "Menü", "Esc", () => MenuOpened?.Invoke());
    }

    /// <summary>Shows the state of a session.</summary>
    public void Refresh(GameSession session)
    {
        var time = session.CurrentTime.ToDateTime();
        _country.Text = session.GetCountry(session.Player).Definition.OfficialName;
        _date.Text = $"{Weekdays[(int)time.DayOfWeek]}, {time:dd.MM.yyyy HH} Uhr";
        _pause.Text = session.Clock.IsPaused ? "Start" : "Pause";
        for (var i = 0; i < _speeds.Count; i++)
        {
            _speeds[i].SetPressedNoSignal(i + 1 == session.Clock.Speed);
        }
    }

    private static Button AddButton(Container parent, string text, string tooltip, Action pressed)
    {
        // Without focus the space bar keeps working as pause key.
        var button = new Button { Text = text, TooltipText = tooltip, FocusMode = FocusModeEnum.None };
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }
}
