using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>On whom the player's country depends, who depends on it, and which colonies and conquered countries it rules.</summary>
internal sealed partial class EmpirePage : VBoxContainer
{
    private const int NameWidth = 170;
    private const int MeterWidth = 120;

    private readonly Action<Func<CountryId, GameCommand>> _choose;
    private readonly Sheet _own;
    private readonly Button _break;
    private readonly VBoxContainer _subjectPart;
    private readonly VBoxContainer _peoplePart;
    private readonly Label _none;
    private readonly List<LandRow> _subjects = [];
    private readonly List<LandRow> _peoples = [];
    private GameSession? _last;

    /// <summary>The step that was pressed once. It cannot be taken back, so it needs a second click.</summary>
    private GameCommand? _asked;

    public EmpirePage(float width, Action<Func<CountryId, GameCommand>> choose)
    {
        _choose = choose;
        AddThemeConstantOverride("separation", 8);
        AddChild(_own = new Sheet(width));
        _break = Texts.AddButton(this, string.Empty, () => Choose(new BreakFree(_last!.Player)));
        _none = AddNote(this, width, "Dein Land beherrscht keine anderen Länder.");
        _subjectPart = AddPart("Abhängige Länder", width,
            "Sie zahlen einen Teil ihrer Steuern an dich und kämpfen in deinen Kriegen mit. Bei voller Selbstständigkeit sind sie frei. Deine Truppen im Land bremsen das.");
        _peoplePart = AddPart("Kolonien und eroberte Länder", width,
            "Der Balken zeigt, wie stark die Menschen Unabhängigkeit fordern. Bei 100 % macht sich ein Land frei, eine Kolonie aber frühestens 1946. Genug Truppen im Land bremsen das.");
        VisibilityChanged += () =>
        {
            _asked = null;
            if (_last is not null)
            {
                Refresh(_last);
            }
        };
    }

    /// <summary>Shows the current state.</summary>
    public void Refresh(GameSession session)
    {
        // Time may stand still when the player opens the page, so the game has to be at hand.
        _last = session;
        if (!IsVisibleInTree())
        {
            return;
        }

        string Name(CountryId id) => session.GetCountry(id).Definition.Name;
        Dependency[] all = [.. session.Dependencies];
        Dependency? own = all.Where(dependency => dependency.Subject == session.Player).Select(dependency => (Dependency?)dependency).FirstOrDefault();
        _own.Visible = own is not null;
        _break.Visible = own is not null;
        if (own is { } bond)
        {
            _own.Show(
            [
                new(LineKind.Section, $"Dein Land ist abhängig von: {Name(bond.Overlord)}"),
                new(LineKind.Meter, "Selbstständigkeit", $"{bond.Autonomy * 100 / Dependency.Full} %", Sheet.Good, bond.Autonomy * 100 / Dependency.Full),
                new(LineKind.Row, "Abgaben", $"{bond.TributePercent} % der Steuern", Sheet.Bad),
                new(LineKind.Text, "Über Krieg, Frieden und Verträge entscheidet das andere Land. Ab 50 % Selbstständigkeit kannst du dich lossagen.", Color: Sheet.Muted),
            ]);
            Show(_break, session, new BreakFree(session.Player), "Unabhängigkeit erklären", "Das Bündnis endet, und das andere Land nimmt es dir übel");
        }

        Dependency[] subjects = [.. all.Where(dependency => dependency.Overlord == session.Player)
            .OrderBy(dependency => Name(dependency.Subject), StringComparer.Create(Texts.Numbers, false))];
        _subjectPart.Visible = subjects.Length > 0;
        Resize(_subjects, _subjectPart, subjects.Length, 1);
        for (var i = 0; i < subjects.Length; i++)
        {
            var subject = subjects[i];
            _subjects[i].Show(Name(subject.Subject), subject.Autonomy * 100 / Dependency.Full, Sheet.Good, $"Zahlt dir {subject.TributePercent} % seiner Steuern");
            Show(_subjects[i], 0, session, new ReleaseSubject(session.Player, subject.Subject), "Freigeben", "Das Land wird unabhängig und merkt sich das im Guten");
        }

        UnrestInfo[] peoples = [.. session.Unrest.Where(entry => entry.Occupier == session.Player)
            .OrderByDescending(entry => entry.Percent).ThenBy(entry => Name(entry.Country), StringComparer.Create(Texts.Numbers, false))];
        _peoplePart.Visible = peoples.Length > 0;
        Resize(_peoples, _peoplePart, peoples.Length, 2);
        for (var i = 0; i < peoples.Length; i++)
        {
            var people = peoples[i];
            _peoples[i].Show(
                Name(people.Country),
                people.Percent,
                people.Percent >= 70 ? Sheet.Bad : Sheet.Warning,
                $"{(people.IsColony ? "Kolonie" : "Erobertes Land")}. Truppen dort: {people.Garrison} von {people.NeededGarrison} nötigen");
            Show(_peoples[i], 0, session, new ReleaseCountry(session.Player, people.Country, true), "Abhängig", "Das Land bekommt eine eigene Regierung, bleibt aber von dir abhängig");
            Show(_peoples[i], 1, session, new ReleaseCountry(session.Player, people.Country, false), "Freigeben", "Das Land wird ganz unabhängig");
        }

        _none.Visible = own is null && subjects.Length == 0 && peoples.Length == 0;
    }

    private VBoxContainer AddPart(string title, float width, string help)
    {
        var part = new VBoxContainer();
        part.AddThemeConstantOverride("separation", 4);
        AddChild(part);
        Sheet.AddSection(part, title);
        AddNote(part, width, help);
        return part;
    }

    private static Label AddNote(VBoxContainer column, float width, string text)
    {
        var label = new Label
        {
            Text = text,
            ThemeTypeVariation = "NoteLabel",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(width, 0),
        };
        column.AddChild(label);
        return label;
    }

    /// <summary>Rows are reused, so that a click is never lost while time runs.</summary>
    private void Resize(List<LandRow> rows, VBoxContainer part, int count, int buttons)
    {
        while (rows.Count < count)
        {
            var row = new LandRow(buttons, Choose);
            part.AddChild(row);
            rows.Add(row);
        }

        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].Visible = i < count;
        }
    }

    private void Show(LandRow row, int button, GameSession session, GameCommand command, string text, string help)
    {
        row.Commands[button] = command;
        Show(row.Buttons[button], session, command, text, help);
    }

    private void Show(Button button, GameSession session, GameCommand command, string text, string help)
    {
        var check = session.CheckDependency(command);
        button.Disabled = check != CommandResult.Accepted;
        button.TooltipText = button.Disabled ? Texts.Refusal(check) : help;
        button.Text = _asked == command && !button.Disabled ? "Wirklich?" : text;
    }

    private void Choose(GameCommand command)
    {
        if (_asked != command)
        {
            _asked = command;
            Refresh(_last!);
            return;
        }

        _asked = null;
        _choose(_ => command);
    }

    /// <summary>One country with a bar and what can be done with it.</summary>
    private sealed partial class LandRow : HBoxContainer
    {
        private readonly Label _name = new() { CustomMinimumSize = new Vector2(NameWidth, 0), ClipText = true, MouseFilter = MouseFilterEnum.Stop };
        private readonly ProgressBar _bar = new()
        {
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(MeterWidth, 10),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };

        private readonly StyleBoxFlat _fill = new();
        private readonly Label _percent = new() { CustomMinimumSize = new Vector2(50, 0), HorizontalAlignment = HorizontalAlignment.Right };

        public LandRow(int buttons, Action<GameCommand> choose)
        {
            AddThemeConstantOverride("separation", 8);
            _bar.AddThemeStyleboxOverride("fill", _fill);
            AddChild(_name);
            AddChild(_bar);
            AddChild(_percent);
            Commands = new GameCommand[buttons];
            Buttons = new Button[buttons];
            for (var i = 0; i < buttons; i++)
            {
                var index = i;
                Buttons[i] = Texts.AddButton(this, string.Empty, () => choose(Commands[index]));
                Buttons[i].CustomMinimumSize = new Vector2(92, 0);
            }
        }

        /// <summary>What the buttons do now.</summary>
        public GameCommand[] Commands { get; }

        public Button[] Buttons { get; }

        public void Show(string name, int percent, Color color, string help)
        {
            _name.Text = name;
            _name.TooltipText = $"{name}. {help}";
            _bar.Value = percent;
            _bar.TooltipText = help;
            _fill.BgColor = color;
            _percent.Text = $"{percent} %";
        }
    }
}
