using System.Globalization;
using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Menu for starting, saving and loading games. It only reports what the player wants.</summary>
public partial class GameMenu : PanelContainer
{
    private const string CreditsPath = "res://Art/credits.txt";

    private VBoxContainer _countries = null!;
    private VBoxContainer _saves = null!;
    private HBoxContainer _saveRow = null!;
    private LineEdit _name = null!;
    private Label _message = null!;
    private Button _resume = null!;

    /// <summary>Raised when the player begins a new game.</summary>
    public event Action<CountryId>? CountryChosen;

    /// <summary>Raised when the player saves under a name.</summary>
    public event Action<string>? SaveRequested;

    /// <summary>Raised when the player loads a game.</summary>
    public event Action<string>? LoadRequested;

    /// <summary>Raised when the player leaves the game.</summary>
    public event Action? QuitRequested;

    public override void _Ready()
    {
        var margin = new MarginContainer();
        foreach (var side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" })
        {
            margin.AddThemeConstantOverride(side, 18);
        }

        AddChild(margin);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(720, 0) };
        column.AddThemeConstantOverride("separation", 12);
        margin.AddChild(column);
        column.AddChild(new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://Art/ui/logo.png"),
            CustomMinimumSize = new Vector2(0, 100),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps,
        });

        var halves = new HBoxContainer();
        halves.AddThemeConstantOverride("separation", 24);
        column.AddChild(halves);
        _countries = AddHalf(halves, "Neues Spiel 1936");
        var right = AddHalf(halves, "Spielstände");
        _saveRow = new HBoxContainer();
        right.AddChild(_saveRow);
        _name = new LineEdit
        {
            PlaceholderText = "Name des Spielstands",
            MaxLength = SaveGameName.MaxLength,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _name.TextSubmitted += name => SaveRequested?.Invoke(name.Trim());
        _saveRow.AddChild(_name);
        AddButton(_saveRow, "Speichern", () => SaveRequested?.Invoke(_name.Text.Trim()));
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 240) };
        right.AddChild(scroll);
        _saves = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_saves);

        _message = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center };
        column.AddChild(_message);
        var bottom = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        column.AddChild(bottom);
        _resume = AddButton(bottom, "Weiterspielen", Hide);
        var credits = new ScrollContainer { CustomMinimumSize = new Vector2(0, 330), Visible = false };
        column.AddChild(credits);
        column.MoveChild(credits, halves.GetIndex());
        credits.AddChild(new Label
        {
            Text = LoadCredits(),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        });
        AddButton(bottom, "Quellen und Lizenzen", () =>
        {
            credits.Visible = !credits.Visible;
            halves.Visible = !credits.Visible;
        });
        AddButton(bottom, "Spiel beenden", () => QuitRequested?.Invoke());
    }

    /// <summary>Opens the menu or refreshes it.</summary>
    /// <param name="countries">The countries to choose from.</param>
    /// <param name="saves">The saved games.</param>
    /// <param name="running">Whether a game is running that can be saved or continued.</param>
    /// <param name="message">A note for the player.</param>
    public void Open(
        IEnumerable<CountryDefinition> countries, IEnumerable<SaveGameInfo> saves, bool running, string message = "")
    {
        Clear(_countries);
        foreach (var country in countries)
        {
            AddButton(_countries, country.Name, () => CountryChosen?.Invoke(country.Id));
        }

        Clear(_saves);
        foreach (var save in saves)
        {
            var date = save.SavedAt.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
            AddButton(_saves, $"{save.Name}   ({date})", () => LoadRequested?.Invoke(save.Name));
        }

        _saveRow.Visible = running;
        _resume.Visible = running;
        _message.Text = message;
        _message.Visible = message.Length > 0;
        Show();
    }

    /// <summary>The licences demand these texts, so the game must not start without them.</summary>
    private static string LoadCredits()
    {
        var text = Godot.FileAccess.GetFileAsString(CreditsPath);
        return text.Length > 0 ? text : throw new FileNotFoundException($"{CreditsPath}: {Godot.FileAccess.GetOpenError()}");
    }

    private static VBoxContainer AddHalf(Container parent, string title)
    {
        var half = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        half.AddThemeConstantOverride("separation", 8);
        parent.AddChild(half);
        Sheet.AddSection(half, title);
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 6);
        half.AddChild(content);
        return content;
    }

    private static Button AddButton(Container parent, string text, Action pressed)
    {
        var button = new Button { Text = text, ClipText = parent is not HBoxContainer, FocusMode = FocusModeEnum.None };
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    private static void Clear(VBoxContainer container)
    {
        foreach (var child in container.GetChildren())
        {
            container.RemoveChild(child);
            child.QueueFree();
        }
    }
}
