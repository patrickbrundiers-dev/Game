using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Lists the selected divisions with their state.</summary>
public partial class UnitPanel : PanelContainer
{
    private const int MaxLines = 10;

    private RichTextLabel _text = null!;
    private Button _stop = null!;

    /// <summary>Raised when the player stops the selected divisions.</summary>
    public event Action? StopPressed;

    public override void _Ready()
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        AddChild(column);
        _text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, CustomMinimumSize = new Vector2(360, 0) };
        column.AddChild(_text);
        _stop = new Button { Text = "Anhalten", FocusMode = FocusModeEnum.None };
        _stop.Pressed += () => StopPressed?.Invoke();
        column.AddChild(_stop);
    }

    /// <summary>Shows divisions, or hides the panel if there are none.</summary>
    public void Refresh(GameSession session, IReadOnlyList<DivisionInfo> divisions)
    {
        Visible = divisions.Count > 0;
        if (!Visible)
        {
            return;
        }

        var own = divisions[0].Owner == session.Player;
        var lines = divisions.Take(MaxLines).Select(division =>
            $"[b]{division.Name}[/b]\n{Describe(session, division)}");
        var title = divisions.Count == 1
            ? $"{divisions[0].Type.Name}, {divisions[0].Type.KilometresPerDay} km am Tag"
            : $"{divisions.Count} Divisionen";
        var rest = divisions.Count > MaxLines ? $"\n\nund {divisions.Count - MaxLines} weitere" : string.Empty;
        var help = own ? "\n\n[color=#a8b0b8]Rechtsklick auf eine Provinz: marschieren[/color]" : string.Empty;
        _text.Text = $"[font_size=20][b]{title}[/b][/font_size]\n\n{string.Join('\n', lines)}{rest}{help}";
        _stop.Visible = own && divisions.Any(division => division.Path.Count > 0);
    }

    private static string Describe(GameSession session, DivisionInfo division)
    {
        string Name(ProvinceId id) => session.GetProvince(id).Definition.Name;
        if (division.Path.Count == 0)
        {
            return $"Steht in {Name(division.Location)}";
        }

        var arrival = session.CurrentTime.ToDateTime().AddHours(division.HoursToTarget);
        return $"Nach {Name(division.Path[^1])}, Ankunft {arrival:dd.MM.yyyy HH} Uhr";
    }
}
