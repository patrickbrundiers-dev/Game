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

    /// <summary>Raised when the player opens or closes the panel of the country.</summary>
    public event Action? CountryToggled;

    /// <summary>Raised when the player opens the menu.</summary>
    public event Action? MenuOpened;

    public override void _Ready()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        AddChild(row);

        Texts.AddButton(row, "Wirtschaft und Heer", () => CountryToggled?.Invoke(), "Taste P");
        _country = new Label
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        row.AddChild(_country);
        _date = new Label { CustomMinimumSize = new Vector2(250, 0), HorizontalAlignment = HorizontalAlignment.Right };
        row.AddChild(_date);
        _pause = Texts.AddButton(row, string.Empty, () => PauseToggled?.Invoke(), "Leertaste");
        _pause.CustomMinimumSize = new Vector2(90, 0);
        for (var speed = 1; speed <= GameClock.SpeedCount; speed++)
        {
            var chosen = speed;
            var button = Texts.AddButton(
                row, $"{speed}", () => SpeedChosen?.Invoke(chosen), $"Geschwindigkeit {speed}, Taste {speed}");
            button.ToggleMode = true;
            _speeds.Add(button);
        }

        Texts.AddButton(row, "Menü", () => MenuOpened?.Invoke(), "Esc");
    }

    /// <summary>Shows the state of a session.</summary>
    public void Refresh(GameSession session)
    {
        var time = session.CurrentTime.ToDateTime();
        var country = session.GetCountry(session.Player);
        _country.Text = country.Enemies.Count == 0
            ? country.Definition.OfficialName
            : $"{country.Definition.OfficialName}   –   Krieg gegen "
                + string.Join(", ", country.Enemies.Select(enemy => session.GetCountry(enemy).Definition.Name));
        _date.Text = $"{Weekdays[(int)time.DayOfWeek]}, {time:dd.MM.yyyy HH} Uhr";
        _pause.Text = session.Clock.IsPaused ? "Start" : "Pause";
        for (var i = 0; i < _speeds.Count; i++)
        {
            _speeds[i].SetPressedNoSignal(i + 1 == session.Clock.Speed);
        }
    }
}
