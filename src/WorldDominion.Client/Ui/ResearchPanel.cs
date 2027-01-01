using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>The research of the player's country: the tree, the chosen technology and the queue.</summary>
public partial class ResearchPanel : PanelContainer
{
    private const float DetailWidth = 340;

    private readonly ResearchTree _tree = new() { MouseFilter = MouseFilterEnum.Pass };
    private TitleBar _title = null!;
    private Label _summary = null!;
    private CheckBox _automatic = null!;
    private ScrollContainer _scroll = null!;
    private Sheet _details = null!;
    private Button _research = null!;
    private Button _cancel = null!;
    private OptionButton _countries = null!;
    private List<CountryDefinition> _listed = [];
    private GameSession? _session;
    private CountryId? _country;

    /// <summary>Raised with every decision of the player.</summary>
    public event Action<Func<CountryId, GameCommand>>? CommandChosen;

    public override void _Ready()
    {
        (_title, var column) = TitleBar.AddTo(this, "Forschung");
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 16);
        column.AddChild(head);
        _summary = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        head.AddChild(_summary);
        _countries = new OptionButton { FocusMode = FocusModeEnum.None, TooltipText = "Zeigt den Baum eines anderen Landes" };
        _countries.ItemSelected += index => ShowCountry(_listed[(int)index].Id);
        head.AddChild(_countries);
        _automatic = new CheckBox
        {
            Text = "Forscher wählen selbst, wenn die Liste leer ist",
            FocusMode = FocusModeEnum.None,
        };
        Texts.Lighten(_automatic);

        _automatic.Pressed += () => CommandChosen?.Invoke(player => new SetAutomaticResearch(player, _automatic.ButtonPressed));
        head.AddChild(_automatic);
        Texts.AddButton(head, "Zur Gegenwart", ShowPresent, "Zeigt, woran dein Land gerade arbeiten kann");
        Texts.AddButton(head, "Schließen", Hide, "Taste F");

        var body = new HBoxContainer();
        body.AddThemeConstantOverride("separation", 14);
        column.AddChild(body);
        _scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddChild(_scroll);
        _scroll.AddChild(_tree);
        _tree.Chosen += technology =>
        {
            _tree.Select(technology);
            RefreshDetails();
        };
        _scroll.GetHScrollBar().ValueChanged += value =>
        {
            _tree.Offset = (float)value;
            _tree.QueueRedraw();
        };
        _scroll.GetVScrollBar().ValueChanged += value =>
        {
            _tree.TopOffset = (float)value;
            _tree.QueueRedraw();
        };
        var side = new VBoxContainer { CustomMinimumSize = new Vector2(DetailWidth, 0) };
        side.AddThemeConstantOverride("separation", 8);
        body.AddChild(side);
        _details = new Sheet(DetailWidth - 12);
        var details = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        details.AddChild(_details);
        side.AddChild(details);
        _research = Texts.AddButton(side, "Erforschen", () => Command(id => player => new QueueResearch(player, id)));
        _cancel = Texts.AddButton(side, "Aus der Liste nehmen", () => Command(id => player => new CancelResearch(player, id)),
            "Der Fortschritt bleibt erhalten");
    }

    /// <summary>Opens the page and moves it to what can be researched now.</summary>
    public void Open(GameSession session)
    {
        Fit();
        Show();
        _country = session.Player;
        _countries.Clear();
        _listed = [.. session.Countries.Where(country => session.GetCountry(country.Id).ProvinceCount > 0 || country.Id == session.Player)];
        foreach (var country in _listed)
        {
            _countries.AddItem(country.Name);
        }

        Refresh(session);
        CallDeferred(MethodName.ShowPresent);
    }

    /// <summary>Shows the tree of a country. Only the player's own one can be changed.</summary>
    public void ShowCountry(CountryId country)
    {
        _country = country;
        _tree.Select(null);
        Refresh(_session!);
        CallDeferred(MethodName.ShowPresent);
    }

    /// <summary>Marks a technology and brings it into view.</summary>
    public void Select(TechnologyId technology)
    {
        _tree.Select(technology);
        RefreshDetails();
        _scroll.ScrollHorizontal = (int)(_tree.GetBox(technology).Position.X - (_scroll.Size.X / 2));
    }

    /// <summary>Shows the current state.</summary>
    public void Refresh(GameSession session)
    {
        _session = session;
        if (!Visible)
        {
            return;
        }

        Fit();
        var country = _country ?? session.Player;
        var research = session.GetResearch(country);
        _title.Show($"Forschung: {session.GetCountry(country).Definition.Name}", session.GetCountry(country).Definition);
        _countries.Select(_listed.FindIndex(entry => entry.Id == country));
        _automatic.Visible = country == session.Player;
        var current = research.Queue.Count == 0
            ? research.IsAutomatic ? "Die Forscher beginnen, sobald die Zeit läuft." : "Die Liste ist leer, niemand forscht."
            : $"In Arbeit: {NameOf(session, research.Queue[0])}, noch {DaysLeft(research)} Tage.";
        _summary.Text = $"{Texts.Work(research.Output)} Forschungspunkte am Tag. {current}"
            + (research.Queue.Count > 1 ? $" Danach {research.Queue.Count - 1} weitere." : string.Empty);
        _automatic.SetPressedNoSignal(research.IsAutomatic);
        _tree.Show(country, session.Technologies, research);
        RefreshDetails();
    }

    private static int DaysLeft(ResearchInfo research) =>
        research.Technologies.First(state => state.Id == research.Queue[0]).DaysLeft;

    private static string NameOf(GameSession session, TechnologyId id) =>
        session.Technologies.First(technology => technology.Id == id).Name;

    private void Fit()
    {
        var window = GetViewportRect().Size;
        _scroll.CustomMinimumSize = new Vector2(window.X - DetailWidth - 80, window.Y - 224);
    }

    private void ShowPresent() => _scroll.ScrollHorizontal = Math.Max(0, (int)_tree.FindFrontier() - 340);

    private void Command(Func<TechnologyId, Func<CountryId, GameCommand>> create)
    {
        if (_tree.Selected is { } technology)
        {
            CommandChosen?.Invoke(create(technology));
        }
    }

    private void RefreshDetails()
    {
        if (_session is null)
        {
            return;
        }

        var country = _country ?? _session.Player;
        var research = _session.GetResearch(country);
        _research.Visible = _cancel.Visible = false;
        if (_tree.Selected is not { } id)
        {
            _details.Show(
            [
                new(LineKind.Section, "Vorsprung des Landes"),
                .. research.Bonuses.Select(bonus => new SheetLine(LineKind.Row, Texts.EffectName(bonus), Texts.EffectValue(bonus), Sheet.Good)),
                new(LineKind.Section, "Eigene Entwicklungen"),
                .. _session.Technologies
                    .SelectMany(technology => technology.Origins, (technology, origin) => (technology.Name, Origin: origin))
                    .Where(entry => entry.Origin.Country == country).OrderBy(entry => entry.Origin.Year)
                    .Select(entry => new SheetLine(LineKind.Row, entry.Name, $"{entry.Origin.Year}")),
                new(LineKind.Text, "Klicke auf eine Technologie. Alles, was ihr vorausgeht, kommt mit auf die Liste.", string.Empty, Sheet.Muted),
            ]);
            return;
        }

        var technology = _session.Technologies.First(technology => technology.Id == id);
        var state = research.Technologies.First(state => state.Id == id);
        var isQueued = research.Queue.Contains(id);
        var missing = technology.Requires.Where(required => !research.Technologies.First(other => other.Id == required).IsKnown);
        _details.Show(
        [
            new(LineKind.Section, technology.Name),
            new(LineKind.Text, technology.Text),
            new(LineKind.Row, "Zweig", Texts.Branch(technology.Branch)),
            new(LineKind.Row, "Übliches Jahr", $"{technology.Year}"),
            .. technology.IsNational
                ? new SheetLine[] { new(LineKind.Text, "Nur wer das selbst entwickelt hat, kann es erforschen.", string.Empty, Sheet.Warning) }
                : [],
            .. technology.Origins.Select(origin => new SheetLine(
                LineKind.Row, "Entwickelt von", $"{_session.GetCountry(origin.Country).Definition.Name}, {origin.Year}")),
            .. technology.Effects.Select(effect => new SheetLine(LineKind.Row, Texts.EffectName(effect), Texts.EffectValue(effect), Sheet.Good)),
            .. technology.Effects.Select(effect => Texts.Situation(effect.Kind)).OfType<string>()
                .Select(text => new SheetLine(LineKind.Text, text, string.Empty, Sheet.Muted)),
            .. _session.UnitTypes.Where(type => type.Requires == id).SelectMany(type => new SheetLine[]
            {
                new(LineKind.Row, "Neue Truppe", type.Name, Sheet.Good),
                new(LineKind.Row, "Angriff, Abwehr, Schutz", $"{type.Attack}, {type.Defense}, {type.Protection} %"),
            }),
            .. technology.Effects.Count == 0 && !_session.UnitTypes.Any(type => type.Requires == id)
                ? new SheetLine[] { new(LineKind.Text, "Grundlage für weitere Technologien.", string.Empty, Sheet.Muted) }
                : [],
            .. missing.Select(required => new SheetLine(LineKind.Row, "Fehlt noch", NameOf(_session, required), Sheet.Bad)),
            .. state.IsKnown
                ? new SheetLine[] { new(LineKind.Row, "Stand", "erforscht", Sheet.Good) }
                :
                [
                    new(LineKind.Row, "Preis heute", $"{Texts.Thousandths(state.Price)} Punkte", PriceColor(technology, state)),
                    new(LineKind.Row, "Dauer allein", $"{Texts.Whole(state.DaysLeft)} Tage"),
                    new(LineKind.Meter, "Fortschritt", $"{state.ProgressPercent}", null, state.ProgressPercent),
                ],
            new(LineKind.Row, "Bekannt in", state.KnownBy == 1 ? "1 Land" : $"{state.KnownBy} Ländern"),
        ]);
        _research.Visible = country == _session.Player && !state.IsKnown && !isQueued;
        _cancel.Visible = country == _session.Player && isQueued;
    }

    private static Color? PriceColor(TechnologyDefinition technology, TechnologyInfo state) =>
        state.Price > technology.Cost * 1000L ? Sheet.Bad : state.Price < technology.Cost * 1000L ? Sheet.Good : null;
}
