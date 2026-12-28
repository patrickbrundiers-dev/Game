using Godot;
using WorldDominion.Application;
using WorldDominion.Client.Map;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>
/// The peace conference about a conquered country. The player chooses a country here and then clicks the provinces on the map
/// that it gets.
/// </summary>
public partial class ConferencePanel : PanelContainer
{
    private const float Width = 352;

    /// <summary>Room for everything that is above and below the list of countries.</summary>
    private const float Reserved = 690;
    private const int Step = 5;

    private readonly List<(CountryId Country, Button Button)> _choices = [];
    private TitleBar _title = null!;
    private Label _text = null!;
    private VBoxContainer _countries = null!;
    private ScrollContainer _scroll = null!;
    private Label _reparations = null!;
    private CheckBox _disarm = null!;
    private CheckBox _subject = null!;
    private VBoxContainer _duties = null!;
    private Label _warning = null!;
    private Button _decide = null!;
    private GameSession? _session;
    private PeaceDraft? _draft;
    private CountryId _chosen;

    /// <summary>Raised when the plan has changed, or with null when there is none any more.</summary>
    public event Action<PeaceDraft?>? DraftChanged;

    /// <summary>Raised with the decision of the player.</summary>
    public event Action<GameCommand>? Decided;

    public override void _Ready()
    {
        (_title, var column) = TitleBar.AddTo(this, "Friedenskonferenz");
        _text = AddText(column);
        Sheet.AddSection(column, "Wer bekommt die Provinzen?");
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        column.AddChild(_scroll);
        _countries = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _countries.AddThemeConstantOverride("separation", 3);
        _scroll.AddChild(_countries);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        column.AddChild(row);
        Texts.AddButton(row, "Alles behalten", () => Change(draft => draft.KeepAll()), "Das Land hört auf zu bestehen");
        Texts.AddButton(row, "Heimat zurückgeben", () => Change(draft => draft.ReturnAll()),
            "Jede Provinz geht an das Land, zu dem sie am Anfang gehörte. Eroberte Länder werden wieder frei");

        _duties = new VBoxContainer();
        _duties.AddThemeConstantOverride("separation", 6);
        column.AddChild(_duties);
        Sheet.AddSection(_duties, "Was der Verlierer zehn Jahre lang schuldet");
        var share = new HBoxContainer();
        _duties.AddChild(share);
        Texts.AddButton(share, "−", () => Change(draft => draft.ChangeReparations(-Step)), "Weniger Zahlungen");
        _reparations = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Center };
        share.AddChild(_reparations);
        Texts.AddButton(share, "+", () => Change(draft => draft.ChangeReparations(Step)), "Mehr Zahlungen");
        _disarm = new CheckBox
        {
            Text = "Abrüstung verlangen",
            FocusMode = FocusModeEnum.None,
            TooltipText = "Nur wenige Divisionen, keine Panzer, Schiffe und Flugzeuge, kein Angriffskrieg",
        };
        Texts.Lighten(_disarm);
        _disarm.Pressed += () => Change(draft => draft.Disarm = _disarm.ButtonPressed);
        _duties.AddChild(_disarm);
        _subject = new CheckBox
        {
            Text = "Von dir abhängig machen",
            FocusMode = FocusModeEnum.None,
            TooltipText = "Das Land behält eine eigene Regierung, zahlt dir auf Dauer einen Teil seiner Steuern und kämpft in deinen Kriegen mit",
        };
        Texts.Lighten(_subject);
        _subject.Pressed += () => Change(draft => draft.AsSubject = _subject.ButtonPressed);
        _duties.AddChild(_subject);

        _warning = AddText(column);
        _warning.Modulate = Sheet.Bad;
        _decide = Texts.AddButton(column, "Frieden schließen", () => Decided?.Invoke(_draft!.Command));
    }

    /// <summary>Shows the first conquered country about which the player has to decide, if there is one.</summary>
    public void Refresh(GameSession session)
    {
        var conference = session.ConferencesOfPlayer.FirstOrDefault();
        if (session != _session || conference != _draft?.Conference)
        {
            _session = session;
            _draft = conference is null ? null : new PeaceDraft(session, conference);
            Begin();
        }

        Visible = _draft is not null;
        if (_draft is not null)
        {
            RefreshTexts(_draft);
        }
    }

    /// <summary>Gives a province to the chosen country.</summary>
    /// <returns>False if there is no conference about this province.</returns>
    public bool TryAssign(ProvinceId province)
    {
        if (_draft is null || !_draft.Conference.Provinces.Contains(province))
        {
            return false;
        }

        // A second click takes the province back.
        var country = _draft.GetOwner(province) == _chosen ? _draft.Conference.Victor : _chosen;
        if (_draft.Assign(province, country))
        {
            Change(_ => { });
        }
        else
        {
            _warning.Text = $"{NameOf(_chosen)} hat keinen Anspruch auf {_session!.GetProvince(province).Definition.Name}.";
            _warning.Show();
        }

        return true;
    }

    private void Begin()
    {
        _choices.Clear();
        foreach (var child in _countries.GetChildren())
        {
            _countries.RemoveChild(child);
            child.QueueFree();
        }

        if (_draft is not null)
        {
            _chosen = _draft.Conference.Loser;
            foreach (var country in _draft.Recipients.Prepend(_draft.Conference.Victor))
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 8);
                _countries.AddChild(row);
                row.AddChild(new ColorRect
                {
                    Color = MapView.ColorOf(_session!.GetCountry(country).Definition).Lightened(0.15f),
                    CustomMinimumSize = new Vector2(16, 16),
                    SizeFlagsVertical = SizeFlags.ShrinkCenter,
                });
                var button = Texts.AddButton(row, string.Empty, () =>
                {
                    _chosen = country;
                    RefreshTexts(_draft!);
                }, "Wähle das Land und klicke dann auf der Karte die Provinzen an, die es bekommt");
                button.ToggleMode = true;
                button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                button.Alignment = HorizontalAlignment.Left;
                _choices.Add((country, button));
            }
        }

        // With many partners the list would be higher than the window.
        _scroll.CustomMinimumSize = new Vector2(0, Math.Min(_countries.GetCombinedMinimumSize().Y, GetViewportRect().Size.Y - Reserved));
        DraftChanged?.Invoke(_draft);
    }

    private void Change(Action<PeaceDraft> change)
    {
        change(_draft!);
        RefreshTexts(_draft!);
        DraftChanged?.Invoke(_draft);
    }

    private void RefreshTexts(PeaceDraft draft)
    {
        var conference = draft.Conference;
        var loser = _session!.GetCountry(conference.Loser).Definition;
        _title.Show("Friedenskonferenz", loser);
        _text.Text = $"{loser.Name} hat kapituliert. Wähle ein Land und klicke auf der Karte an, was es bekommt. "
            + $"Ohne Entscheidung bis {Texts.Date(conference.Ends)} behältst du alles.";
        foreach (var (country, button) in _choices)
        {
            button.SetPressedNoSignal(country == _chosen);
            button.Text = $"{NameOf(country)}{(country == conference.Victor ? " (du)" : string.Empty)}: {draft.Count(country)}";
        }

        _duties.Visible = draft.LoserLivesOn;
        _reparations.Text = $"{draft.ReparationPercent} % der Steuern";
        _disarm.SetPressedNoSignal(draft.Disarm);
        _subject.SetPressedNoSignal(draft.AsSubject);
        var check = draft.Check();
        _warning.Text = check == CommandResult.Accepted ? string.Empty : Texts.Refusal(check);
        _warning.Visible = check != CommandResult.Accepted;
        _decide.Disabled = check != CommandResult.Accepted;
    }

    private string NameOf(CountryId country) => _session!.GetCountry(country).Definition.Name;

    private static Label AddText(VBoxContainer column)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Width, 0) };
        column.AddChild(label);
        return label;
    }
}
