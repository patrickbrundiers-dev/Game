using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>
/// Shows an event in the player's country with all possible decisions and what they bring about. It can be folded up, so that
/// the player can look at the map first.
/// </summary>
public partial class EventPanel : PanelContainer
{
    private const float Width = 620;

    private TitleBar _title = null!;
    private VBoxContainer _body = null!;
    private Label _text = null!;
    private VBoxContainer _choices = null!;
    private Label _note = null!;
    private Button _fold = null!;
    private OpenEvent? _shown;
    private bool _isFolded;

    /// <summary>Raised with the decision of the player.</summary>
    public event Action<GameCommand>? Decided;

    public override void _Ready()
    {
        (_title, var column) = TitleBar.AddTo(this, "Ereignis");
        _body = new VBoxContainer { CustomMinimumSize = new Vector2(Width, 0) };
        _body.AddThemeConstantOverride("separation", 10);
        column.AddChild(_body);
        _text = AddText(_body);
        _choices = new VBoxContainer();
        _choices.AddThemeConstantOverride("separation", 10);
        _body.AddChild(_choices);
        var foot = new HBoxContainer();
        foot.AddThemeConstantOverride("separation", 12);
        column.AddChild(foot);
        _note = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, ThemeTypeVariation = "NoteLabel", CustomMinimumSize = new Vector2(320, 0) };
        foot.AddChild(_note);
        _fold = Texts.AddButton(foot, string.Empty, () =>
        {
            _isFolded = !_isFolded;
            Fold();
        });
    }

    /// <summary>Shows the most urgent event about which the player has to decide, if there is one.</summary>
    public void Refresh(GameSession session)
    {
        EventInfo[] events = [.. session.EventsOfPlayer];
        Visible = events.Length > 0;
        if (!Visible)
        {
            _shown = null;
            return;
        }

        var info = events[0];
        if (info.Open != _shown)
        {
            (_shown, _isFolded) = (info.Open, false);
            Fill(session, info);
            Fold();
        }

        // The treasury may have changed since the event happened.
        foreach (var (row, i) in _choices.GetChildren().Select((row, i) => (row, i)))
        {
            var button = row.GetChild<Button>(0);
            button.Disabled = info.Choices[i] != CommandResult.Accepted;
            button.TooltipText = button.Disabled ? Texts.Refusal(info.Choices[i]) : string.Empty;
        }

        var more = events.Length > 1 ? $" Danach: {events.Length - 1} weitere." : string.Empty;
        _note.Text = $"Ohne Entscheidung gilt ab {Texts.Date(info.Open.Ends)}: „{info.Definition.Choices[info.Default].Label}“.{more}";
    }

    private void Fold()
    {
        _body.Visible = !_isFolded;
        _fold.Text = _isFolded ? "Entscheiden" : "Erst die Karte ansehen";
    }

    private void Fill(GameSession session, EventInfo info)
    {
        var (title, text) = NewsTexts.Describe(session, info.Open, info.Definition);
        _title.Show(title, session.GetCountry(info.Open.Partner ?? info.Open.Country).Definition);
        _text.Text = text;
        foreach (var child in _choices.GetChildren())
        {
            _choices.RemoveChild(child);
            child.QueueFree();
        }

        for (var i = 0; i < info.Definition.Choices.Count; i++)
        {
            var (choice, number) = (info.Definition.Choices[i], i);
            var row = new VBoxContainer();
            row.AddThemeConstantOverride("separation", 2);
            _choices.AddChild(row);
            var button = Texts.AddButton(row, choice.Label, () => Decided?.Invoke(new DecideEvent(info.Open.Country, info.Open.Event, number)));
            button.Alignment = HorizontalAlignment.Left;
            var effects = new HFlowContainer();
            effects.AddThemeConstantOverride("h_separation", 18);
            effects.AddThemeConstantOverride("v_separation", 0);
            row.AddChild(effects);
            foreach (var (effect, isGood) in choice.Effects.Select(effect => EventTexts.Describe(session, info, effect)).DefaultIfEmpty(("Ohne weitere Folgen", null)))
            {
                var label = new Label { Text = effect };
                label.AddThemeColorOverride("font_color", isGood switch { true => Sheet.Good, false => Sheet.Bad, _ => Sheet.Muted });
                effects.AddChild(label);
            }
        }
    }

    private static Label AddText(VBoxContainer column)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Width, 0) };
        column.AddChild(label);
        return label;
    }
}
