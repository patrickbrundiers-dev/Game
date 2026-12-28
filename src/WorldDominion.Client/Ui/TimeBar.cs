using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Bar at the top: country, stores, date, pause, speed and menu.</summary>
public partial class TimeBar : PanelContainer
{
    /// <summary>The emblem needs a wide window, otherwise it would cover the numbers.</summary>
    private const float LogoWidth = 1800;

    private const int Gap = 12;
    private const float RoomForLogo = 196;

    private static readonly string[] Weekdays =
        ["Sonntag", "Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag"];

    private readonly List<Button> _speeds = [];
    private readonly Dictionary<GoodId, Chip> _goods = [];
    private readonly FlagPicture _flag = new(new Vector2(57, 38));
    private Label _country = null!;
    private Label _status = null!;
    private Label _date = null!;
    private Label _hour = null!;
    private Button _pause = null!;
    private HBoxContainer _chips = null!;
    private Control _left = null!;
    private Control _right = null!;
    private TextureRect _logo = null!;
    private Chip _factories = null!;
    private Chip _recruits = null!;
    private Chip _money = null!;

    /// <summary>Raised when the player wants to stop or continue.</summary>
    public event Action? PauseToggled;

    /// <summary>Raised when the player chooses a speed from 1.</summary>
    public event Action<int>? SpeedChosen;

    /// <summary>Raised when the player opens or closes the panel of the country.</summary>
    public event Action? CountryToggled;

    /// <summary>Raised when the player opens or closes the technology tree.</summary>
    public event Action? ResearchToggled;

    /// <summary>Raised when the player opens or closes the comparison of the countries.</summary>
    public event Action? ComparisonToggled;

    /// <summary>Raised when the player opens or closes the newspaper.</summary>
    public event Action? NewspaperToggled;

    /// <summary>Raised when the player opens the menu.</summary>
    public event Action? MenuOpened;

    public override void _Ready()
    {
        ThemeTypeVariation = "BarPanel";
        var row = new HBoxContainer();
        AddChild(row);
        var left = AddRow(row, Gap);
        _left = left;
        left.AddChild(_flag);
        (_country, _status) = AddColumn(left, 150, HorizontalAlignment.Left);
        Center(Texts.AddButton(left, "Wirtschaft und Heer", () => CountryToggled?.Invoke(), "Taste P"));
        Center(Texts.AddButton(left, "Forschung", () => ResearchToggled?.Invoke(), "Taste F"));
        Center(Texts.AddButton(left, "Länder", () => ComparisonToggled?.Invoke(), "Alle Länder im Vergleich, Taste L"));
        Center(Texts.AddButton(left, "Zeitung", () => NewspaperToggled?.Invoke(), "Nachrichten aus aller Welt, Taste Z"));
        _chips = AddRow(left, 4);
        _factories = AddChip("factory", "Fabriken");
        _recruits = AddChip("recruit", "Rekruten");
        _money = AddChip("money", "Kasse");

        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        var right = AddRow(row, 5);
        _right = right;
        (_date, _hour) = AddColumn(right, 0, HorizontalAlignment.Right);
        right.AddChild(new Control { CustomMinimumSize = new Vector2(4, 0) });
        _pause = Texts.AddButton(right, string.Empty, () => PauseToggled?.Invoke(), "Leertaste");
        _pause.CustomMinimumSize = new Vector2(72, 0);
        Center(_pause);
        for (var speed = 1; speed <= GameClock.SpeedCount; speed++)
        {
            var chosen = speed;
            var button = Texts.AddButton(
                right, $"{speed}", () => SpeedChosen?.Invoke(chosen), $"Geschwindigkeit {speed}, Taste {speed}");
            button.ToggleMode = true;
            Center(button);
            _speeds.Add(button);
        }

        Center(Texts.AddButton(right, "Menü", () => MenuOpened?.Invoke(), "Esc"));

        // The emblem hangs over the lower edge of the bar, so it does not take part in the layout.
        var overlay = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(overlay);
        _logo = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://Art/ui/logo.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            MouseFilter = MouseFilterEnum.Ignore,
            Size = new Vector2(438, 72),
        };
        overlay.AddChild(_logo);
        Resized += Arrange;
    }

    /// <summary>Shows the state of a session.</summary>
    public void Refresh(GameSession session)
    {
        var time = session.CurrentTime.ToDateTime();
        var country = session.GetCountry(session.Player);
        _flag.Show(country.Definition);
        _country.Text = country.Definition.Name;
        _country.TooltipText = country.Definition.OfficialName;
        _status.Text = country.Enemies.Count == 0
            ? "Im Frieden"
            : "Krieg gegen " + string.Join(", ", country.Enemies.Select(enemy => session.GetCountry(enemy).Definition.Name));
        _status.TooltipText = _status.Text;
        _status.AddThemeColorOverride("font_color", country.Enemies.Count == 0 ? Sheet.Muted : Sheet.Bad);
        _date.Text = $"{Weekdays[(int)time.DayOfWeek]}, {time:dd.MM.yyyy}";
        _hour.Text = $"{time:HH} Uhr";
        _pause.Text = session.Clock.IsPaused ? "Start" : "Pause";
        for (var i = 0; i < _speeds.Count; i++)
        {
            _speeds[i].SetPressedNoSignal(i + 1 == session.Clock.Speed);
        }

        var economy = country.Economy;
        var budget = economy.Budget;
        _factories.Show($"{economy.Industry}", 0);
        _recruits.Show(Texts.Whole(economy.Recruits), 0);
        _money.Show(Texts.Thousandths(economy.Money), budget.Balance);
        foreach (var good in economy.Goods)
        {
            if (!_goods.TryGetValue(good.Definition.Id, out var chip))
            {
                _goods.Add(good.Definition.Id, chip = AddChip(good.Definition.Id.Value.Split('.')[^1], good.Definition.Name));
            }

            chip.Show(Texts.Thousandths(good.Stock), good.Definition.IsRaw ? good.Extraction + good.Trade - good.Usage : 0);
        }

        Arrange();
    }

    /// <summary>Shows as many numbers as there is room for.</summary>
    private void Arrange()
    {
        // Hidden numbers take no room, so the width of the window counts, not the one of the bar.
        var width = GetViewportRect().Size.X;
        _logo.Visible = width >= LogoWidth;
        _logo.Position = new Vector2((width / 2) - _logo.GetParentControl().Position.X - (_logo.Size.X / 2), 0);
        var end = _logo.Visible ? (width / 2) - RoomForLogo : width - _right.GetCombinedMinimumSize().X - 40;
        var used = _left.GetChildren().Cast<Control>().Where(part => part != _chips).Sum(part => part.GetCombinedMinimumSize().X + Gap);
        foreach (var chip in _chips.GetChildren().Cast<Chip>())
        {
            used += chip.GetCombinedMinimumSize().X + 4;
            chip.Visible = chip.HasIcon && used < end;
        }
    }

    private Chip AddChip(string icon, string help)
    {
        var chip = new Chip(icon) { TooltipText = help };
        _chips.AddChild(chip);
        return chip;
    }

    private static HBoxContainer AddRow(Container parent, int separation)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", separation);
        parent.AddChild(row);
        return row;
    }

    private static (Label Title, Label Note) AddColumn(Container parent, float width, HorizontalAlignment alignment)
    {
        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, CustomMinimumSize = new Vector2(width, 0) };
        column.AddThemeConstantOverride("separation", -5);
        parent.AddChild(column);
        var title = Add("TitleLabel", 18);
        return (title, Add("NoteLabel", 16));

        Label Add(string style, int size)
        {
            var label = new Label { ThemeTypeVariation = style, HorizontalAlignment = alignment, MouseFilter = MouseFilterEnum.Pass };
            label.AddThemeFontSizeOverride("font_size", size);
            if (width > 0)
            {
                label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            }

            column.AddChild(label);
            return label;
        }
    }

    private static void Center(Control control) => control.SizeFlagsVertical = SizeFlags.ShrinkCenter;
}
