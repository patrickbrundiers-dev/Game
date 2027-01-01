using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Whom the player's country helps in the wars of others and in movements for independence, and who helps against it.</summary>
internal sealed partial class SupportPage : VBoxContainer
{
    private const int NameWidth = 300;
    private const int Step = 5;

    /// <summary>With more movements than this the list would only hide the important ones.</summary>
    private const int MostMovements = 12;

    private readonly Action<Func<CountryId, GameCommand>> _choose;
    private readonly float _width;
    private readonly VBoxContainer _ownPart;
    private readonly VBoxContainer _warPart;
    private readonly VBoxContainer _movementPart;
    private readonly Label _noWar;
    private readonly Label _volunteers;
    private readonly Sheet _others;
    private readonly List<SupportRow> _own = [];
    private readonly List<ChoiceRow> _wars = [];
    private readonly List<ChoiceRow> _movements = [];
    private GameSession? _last;

    public SupportPage(float width, Action<Func<CountryId, GameCommand>> choose)
    {
        (_width, _choose) = (width, choose);
        AddThemeConstantOverride("separation", 8);
        _ownPart = AddPart("Wen du unterstützt",
            "Geld ist ein Anteil deiner Steuern, Waffen ein Anteil deiner Fabrikarbeit für den Staat. Je mehr du schickst, desto schneller steigt die Spannung. "
            + "Ab 20 % weiß die Gegenseite davon. Bei 100 % schützt dich kein Vertrag mehr vor ihr.");
        _volunteers = AddNote(_ownPart, string.Empty);
        _others = new Sheet(width);
        AddChild(_others);
        _warPart = AddPart("Kriege anderer Länder", "Du kannst einer Seite helfen, ohne selbst zu kämpfen.");
        _noWar = AddNote(_warPart, "Zurzeit führt niemand Krieg, bei dem du helfen kannst.");
        _movementPart = AddPart("Aufstände in Kolonien und besetzten Ländern", "Deine Hilfe lässt den Ruf nach Freiheit schneller wachsen und schwächt so den Herrscher.");
        VisibilityChanged += () =>
        {
            if (_last is not null)
            {
                Refresh(_last);
            }
        };
    }

    /// <summary>Shows the current state.</summary>
    public void Refresh(GameSession session)
    {
        _last = session;
        if (!IsVisibleInTree())
        {
            return;
        }

        string Name(CountryId id) => session.GetCountry(id).Definition.Name;
        SupportInfo[] all = [.. session.Supports];
        SupportInfo[] own = [.. all.Where(info => info.Support.Supporter == session.Player)];
        var free = session.GetFreeVolunteers(session.Player);
        _ownPart.Visible = own.Length > 0;
        _volunteers.Text = free == 0
            ? "Zurzeit kannst du keine weiteren Freiwilligen schicken."
            : $"Freiwillige: Du kannst noch {(free == 1 ? "einen Verband" : $"{free} Verbände")} schicken. Sie kämpfen unter fremder Führung und bekommen dort keinen Ersatz.";
        Resize(_own, _ownPart, own.Length, () => new SupportRow(_width, command => _choose(_ => command)));
        for (var i = 0; i < own.Length; i++)
        {
            _own[i].Show(session, own[i], $"{Name(own[i].Support.Recipient)}{(own[i].Against.Count == 0 ? ", verbündet" : $" gegen {Texts.Names(own[i].Against.Select(Name), 2)}")}");
        }

        ShowOthers(session, all, Name);

        // Those whose enemies like the player's country least come first, the strong ones before the weak.
        var chosen = own.Select(info => info.Support.Recipient).ToHashSet();
        var relations = session.GetRelationsTo(session.Player).ToDictionary(relation => relation.Country, relation => relation.Points);
        var wars = session.CompareCountries().Where(country => country.Enemies > 0 && !chosen.Contains(country.Country) && CanHelp(session, country.Country))
            .Select(country => (country.Country, country.Power, Against: session.GetCountry(country.Country).Enemies))
            .OrderBy(entry => entry.Against.Min(enemy => relations.GetValueOrDefault(enemy))).ThenByDescending(entry => entry.Power).ThenBy(entry => entry.Country).ToArray();
        _noWar.Visible = wars.Length == 0;
        Resize(_wars, _warPart, wars.Length, CreateChoice);
        for (var i = 0; i < wars.Length; i++)
        {
            _wars[i].Show(session, wars[i].Country, $"{Name(wars[i].Country)} gegen {Texts.Names(wars[i].Against.Select(Name), 2)}", string.Empty);
        }

        var movements = session.Unrest.Where(entry => entry.Occupier != session.Player && !chosen.Contains(entry.Country) && CanHelp(session, entry.Country))
            .OrderByDescending(entry => entry.Percent).ThenBy(entry => entry.Country).Take(MostMovements).ToArray();
        _movementPart.Visible = movements.Length > 0;
        Resize(_movements, _movementPart, movements.Length, CreateChoice);
        for (var i = 0; i < movements.Length; i++)
        {
            _movements[i].Show(session, movements[i].Country, $"{Name(movements[i].Country)} gegen {Name(movements[i].Occupier)}", $"{movements[i].Percent} %");
        }
    }

    private void ShowOthers(GameSession session, SupportInfo[] all, Func<CountryId, string> name)
    {
        List<SheetLine> lines = [];
        AddLines("Wer dir hilft", all.Where(info => info.Support.Recipient == session.Player && IsSending(info)), Sheet.Good, info => name(info.Support.Supporter));
        AddLines(
            "Wer deinen Gegnern hilft",
            all.Where(info => info.Against.Contains(session.Player) && info.Support.Tension >= ForeignSupport.Known && IsSending(info)),
            Sheet.Bad,
            info => $"{name(info.Support.Supporter)} hilft {name(info.Support.Recipient)}");
        _others.Visible = lines.Count > 0;
        _others.Show(lines);

        void AddLines(string title, IEnumerable<SupportInfo> entries, Color color, Func<SupportInfo, string> describe)
        {
            var found = entries.ToArray();
            if (found.Length > 0)
            {
                lines.Add(new(LineKind.Section, title));
                lines.AddRange(found.Select(info => new SheetLine(LineKind.Row, describe(info), DescribeHelp(info), color)));
            }
        }

        static bool IsSending(SupportInfo info) => info.Support.IsActive || info.Volunteers > 0;
    }

    private static string DescribeHelp(SupportInfo info) => string.Join(", ", new[]
    {
        info.Support.MoneyPercent > 0 ? "Geld" : null,
        info.Support.ArmsPercent > 0 ? "Waffen" : null,
        info.Volunteers > 0 ? $"{info.Volunteers} Verbände" : null,
    }.OfType<string>());

    private static bool CanHelp(GameSession session, CountryId country) =>
        session.CheckSupport(new SetSupport(session.Player, country, 1, 0)) is CommandResult.Accepted or CommandResult.TooMuchSupport or CommandResult.Dependent;

    private ChoiceRow CreateChoice() => new(command => _choose(_ => command));

    private VBoxContainer AddPart(string title, string help)
    {
        var part = new VBoxContainer();
        part.AddThemeConstantOverride("separation", 4);
        AddChild(part);
        Sheet.AddSection(part, title);
        AddNote(part, help);
        return part;
    }

    private Label AddNote(VBoxContainer column, string text)
    {
        var label = new Label
        {
            Text = text,
            ThemeTypeVariation = "NoteLabel",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(_width, 0),
        };
        column.AddChild(label);
        return label;
    }

    /// <summary>Rows are reused, so that a click is never lost while time runs.</summary>
    private static void Resize<T>(List<T> rows, VBoxContainer part, int count, Func<T> create)
        where T : Control
    {
        while (rows.Count < count)
        {
            var row = create();
            part.AddChild(row);
            rows.Add(row);
        }

        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].Visible = i < count;
        }
    }

    private static void Show(Button button, GameSession session, GameCommand? command, string help, CommandResult whenMissing = CommandResult.InvalidValue)
    {
        var check = command is null ? whenMissing : session.CheckSupport(command);
        button.Disabled = check != CommandResult.Accepted;
        button.TooltipText = button.Disabled ? Texts.Refusal(check) : help;
    }

    /// <summary>A side in a war or a movement that the player could help.</summary>
    private sealed partial class ChoiceRow : HBoxContainer
    {
        private readonly Label _name = new() { CustomMinimumSize = new Vector2(NameWidth + 100, 0), ClipText = true, MouseFilter = MouseFilterEnum.Stop };
        private readonly Label _state = new() { CustomMinimumSize = new Vector2(60, 0), HorizontalAlignment = HorizontalAlignment.Right };
        private readonly Button _help;
        private SetSupport? _command;

        public ChoiceRow(Action<GameCommand> choose)
        {
            AddThemeConstantOverride("separation", 8);
            AddChild(_name);
            AddChild(_state);
            _help = Texts.AddButton(this, "Unterstützen", () => choose(_command!));
        }

        public void Show(GameSession session, CountryId country, string name, string state)
        {
            (_name.Text, _name.TooltipText, _state.Text) = (name, name, state);
            _command = new SetSupport(session.Player, country, Step, Step);
            SupportPage.Show(_help, session, _command, $"Beginnt mit {Step} % der Steuern und {Step} % der Arbeit für den Staat");
        }
    }

    /// <summary>Someone whom the player helps, with everything that can be changed about it.</summary>
    private sealed partial class SupportRow : VBoxContainer
    {
        private readonly Label _name = new() { ClipText = true, MouseFilter = MouseFilterEnum.Stop };
        private readonly Sheet _sheet;
        private readonly Label _money = new() { CustomMinimumSize = new Vector2(100, 0), HorizontalAlignment = HorizontalAlignment.Center };
        private readonly Label _arms = new() { CustomMinimumSize = new Vector2(110, 0), HorizontalAlignment = HorizontalAlignment.Center };
        private readonly (Button Button, int Money, int Arms)[] _changes;
        private readonly Button _division;
        private readonly Button _wing;
        private readonly Button _recall;
        private readonly Button _stop;
        private readonly HBoxContainer _troops = new();
        private ForeignSupport _support;
        private GameCommand? _sendDivision;
        private GameCommand? _sendWing;

        public SupportRow(float width, Action<GameCommand> choose)
        {
            AddThemeConstantOverride("separation", 4);
            AddChild(_name);
            AddChild(_sheet = new Sheet(width));
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            AddChild(row);
            var lessMoney = AddChange("−", -Step, 0);
            row.AddChild(_money);
            var moreMoney = AddChange("+", Step, 0);
            row.AddChild(new Control { CustomMinimumSize = new Vector2(16, 0) });
            var lessArms = AddChange("−", 0, -Step);
            row.AddChild(_arms);
            var moreArms = AddChange("+", 0, Step);
            _changes = [(lessMoney, -Step, 0), (moreMoney, Step, 0), (lessArms, 0, -Step), (moreArms, 0, Step)];
            row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
            _stop = Texts.AddButton(row, "Hilfe beenden", () => choose(Change(-_support.MoneyPercent, -_support.ArmsPercent)));
            _troops.AddThemeConstantOverride("separation", 6);
            AddChild(_troops);
            _division = Texts.AddButton(_troops, "Division schicken", () => Give(_sendDivision));
            _wing = Texts.AddButton(_troops, "Geschwader schicken", () => Give(_sendWing));
            _recall = Texts.AddButton(_troops, "Freiwillige heimholen", () => choose(new RecallVolunteers(_support.Supporter, _support.Recipient)));
            AddChild(new HSeparator());

            Button AddChange(string text, int money, int arms) => Texts.AddButton(row, text, () => choose(Change(money, arms)));

            void Give(GameCommand? command)
            {
                if (command is not null)
                {
                    choose(command);
                }
            }
        }

        public void Show(GameSession session, SupportInfo info, string name)
        {
            _support = info.Support;
            (_name.Text, _name.TooltipText) = (name, name);
            var isMovement = info.UnrestPerMonth > 0 || session.GetCountry(_support.Recipient).ProvinceCount == 0;
            var tension = _support.Tension * 100 / ForeignSupport.Full;
            _sheet.Show(
            [
                info.Against.Count == 0 || (_support is { Tension: 0, IsActive: true } && info.TensionPerMonth == 0)
                    ? new(LineKind.Row, "Spannung", "keine, ihr seid Verbündete", Sheet.Good)
                    : new(LineKind.Meter, _support.Tension >= ForeignSupport.Known ? "Spannung, die Gegenseite weiß Bescheid" : "Spannung, noch geheim",
                    $"{tension} %, {Texts.Signed(info.TensionPerMonth / 10)} im Monat",
                    tension >= 70 ? Sheet.Bad : _support.Tension >= ForeignSupport.Known ? Sheet.Warning : Sheet.Good, tension),
                new(LineKind.Row, "Bisher geschickt", $"{Texts.Thousandths(_support.Money)} Geld, Waffen für {Texts.Thousandths(_support.Arms)} Fabriktage"),
                isMovement
                    ? info.UnrestPerMonth == 0
                        ? new(LineKind.Row, "Ruf nach Freiheit", "bekommt gerade keine Hilfe")
                        : new(LineKind.Row, "Ruf nach Freiheit", $"wächst um {(info.UnrestPerMonth / 10.0).ToString("0.#", Texts.Numbers)} % im Monat schneller", Sheet.Good)
                    : new(LineKind.Row, "Freiwillige im Einsatz", info.Volunteers == 0 ? "keine" : $"{info.Volunteers} Verbände"),
            ]);
            _money.Text = $"Geld {_support.MoneyPercent} %";
            _arms.Text = $"Waffen {_support.ArmsPercent} %";
            foreach (var (button, money, arms) in _changes)
            {
                var change = Change(money, arms);
                SupportPage.Show(button, session, change, $"Dann {change.MoneyPercent} % der Steuern und {change.ArmsPercent} % der Arbeit");
                button.Disabled |= change.MoneyPercent == _support.MoneyPercent && change.ArmsPercent == _support.ArmsPercent;
            }

            _stop.Disabled = !_support.IsActive;
            _stop.TooltipText = _support.IsActive ? "Du schickst nichts mehr. Die Spannung sinkt dann langsam" : "Du schickst schon nichts mehr";
            _troops.Visible = !isMovement;
            _sendDivision = Send(session.FindVolunteer(_support.Recipient, isAir: false));
            _sendWing = Send(session.FindVolunteer(_support.Recipient, isAir: true));
            var isFull = session.GetFreeVolunteers(session.Player) == 0;
            SupportPage.Show(_division, session, _sendDivision, "Schickt eine Division, die in deinem Land steht. Divisionen ohne Heeresgruppe gehen zuerst", isFull ? CommandResult.TooManyVolunteers : CommandResult.NotReady);
            SupportPage.Show(_wing, session, _sendWing, "Schickt ein Geschwader aus deinem Land", isFull ? CommandResult.TooManyVolunteers : CommandResult.NotReady);
            _recall.Disabled = info.Volunteers == 0;
        }

        private SetSupport Change(int money, int arms) => new(
            _support.Supporter,
            _support.Recipient,
            Math.Clamp(_support.MoneyPercent + money, 0, ForeignSupport.MostPercent),
            Math.Clamp(_support.ArmsPercent + arms, 0, ForeignSupport.MostPercent));

        private SendVolunteers? Send(DivisionId? division) => division is { } id ? new(_support.Supporter, id, _support.Recipient) : null;
    }
}
