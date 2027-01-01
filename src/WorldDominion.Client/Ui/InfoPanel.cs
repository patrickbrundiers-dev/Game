using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Shows facts about the selected sea zone or province and its country, and lets the player deal with it.</summary>
public partial class InfoPanel : PanelContainer
{
    /// <summary>The end of a treaty is shown this long before.</summary>
    private const int NoticeHours = 90 * 24;

    private const int MostReasons = 3;

    private const float Width = 330;

    /// <summary>Height of the bar at the top, the title and all margins.</summary>
    private const float Reserved = 150;

    private TitleBar _title = null!;
    private Sheet _sheet = null!;
    private ScrollContainer _scroll = null!;
    private readonly List<GameCommand> _commands = [];
    private VBoxContainer _buttons = null!;
    private CountryId? _country;
    private GameCommand? _confirming;
    private string _warning = string.Empty;

    /// <summary>Raised with the step the player has chosen. Declarations of war are confirmed first.</summary>
    public event Action<GameCommand>? ActionChosen;

    public override void _Ready()
    {
        (_title, var column) = TitleBar.AddTo(this);
        _sheet = new Sheet(Width);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _scroll.AddChild(_sheet);
        column.AddChild(_scroll);
        _buttons = new VBoxContainer();
        _buttons.AddThemeConstantOverride("separation", 4);
        column.AddChild(_buttons);
        _sheet.MinimumSizeChanged += Fit;
        _buttons.MinimumSizeChanged += Fit;
        GetViewport().SizeChanged += Fit;
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Fit;

    /// <summary>The panel grows with its text up to the bar at the top. Beyond that the text can be scrolled.</summary>
    private void Fit()
    {
        var room = GetViewportRect().Size.Y - Reserved - _buttons.GetCombinedMinimumSize().Y;
        _scroll.CustomMinimumSize = new Vector2(0, Math.Min(_sheet.GetCombinedMinimumSize().Y, room));
    }

    /// <summary>Fills and shows the panel.</summary>
    public void ShowProvince(GameSession session, ProvinceId id)
    {
        var province = session.GetProvince(id);
        var country = session.GetCountry(province.Owner);
        var definition = country.Definition;
        if (_country != province.Owner || !Visible)
        {
            _country = province.Owner;
            _confirming = null;
        }

        string Name(CountryId other) => session.GetCountry(other).Definition.Name;
        _title.Show(definition.Name, definition);
        List<SheetLine> lines =
        [
            new(LineKind.Text, definition.OfficialName, Color: Sheet.Muted),
            .. DescribeBattle(session, new(id), Name),
            new(LineKind.Section, "Staat"),
            new(LineKind.Row, "Regierungsform", country.Politics is { State.FormSince: not null } changed ? Texts.Form(changed.State.Form) : definition.Government),
            .. country.Politics is not { } politics
                ? Array.Empty<SheetLine>()
                :
                [
                    new(LineKind.Row, "An der Macht", politics.Ruling.Name),
                    new(LineKind.Row, "Zufriedenheit", $"{politics.State.Satisfaction / 10} %", Texts.SatisfactionColor(politics.State.Satisfaction)),
                ],
            new(LineKind.Row, "Hauptstadt", definition.Capital.Name),
            new(LineKind.Row, "Einwohner", $"{Texts.Millions(country.Economy.Population)}, {Texts.Growth(country.Economy.Growth)}"),
            new(LineKind.Row, "Fläche", $"{Texts.Whole(country.AreaSquareKilometres)} km²"),
            new(LineKind.Row, "Provinzen", Texts.Whole(country.ProvinceCount)),
            new(LineKind.Row, "Fabriken", Texts.Whole(country.Economy.Industry)),
            new(LineKind.Row, "Divisionen", Texts.Whole(country.DivisionCount)),
            new(LineKind.Row, "Geschwader", $"{Texts.Whole(country.SquadronCount)} zur See, {Texts.Whole(country.WingCount)} in der Luft"),
        ];
        SheetLine[] relations = [.. DescribeTreaties(country, Name, session.CurrentTime)];
        relations = [.. relations, .. country.Duties.Select(duty => duty.Country == definition.Id
            ? new SheetLine(LineKind.Row, $"Schuldet {Name(duty.To)}", Texts.Duty(duty), Sheet.Warning)
            : new SheetLine(LineKind.Row, $"Bekommt von {Name(duty.Country)}", Texts.Duty(duty)))];
        relations = [.. relations, .. DescribeDependence(session, definition.Id, Name)];
        relations = [.. relations, .. DescribeNuclear(session, definition.Id, Name)];
        SheetLine[] attitude = [.. DescribeAttitude(session, definition.Id, Name)];
        if (attitude.Length > 0 || relations.Length > 0 || country.Enemies.Count > 0)
        {
            lines.Add(new(LineKind.Section, "Beziehungen"));
            lines.AddRange(attitude);
            lines.AddRange(relations);
        }

        if (country.Enemies.Count > 0)
        {
            lines.Add(new(LineKind.Row, "Im Krieg mit", Texts.Names(country.Enemies.Select(Name)), Sheet.Bad));
            lines.Add(new(LineKind.Meter, "Kapitulation", $"{country.SurrenderPercent} %", Sheet.Bad, country.SurrenderPercent));
        }

        lines.Add(new(LineKind.Section, $"Provinz {province.Definition.Name}"));
        if (province.Controller != province.Owner)
        {
            lines.Add(new(LineKind.Row, "Besetzt von", Name(province.Controller), Sheet.Bad));
        }

        if (session.GetMovement(id) is { } movement)
        {
            lines.Add(new(LineKind.Row, "Kolonie, will werden", Name(movement.Country)));
            lines.Add(new(LineKind.Meter, "Ruf nach Freiheit", $"{movement.Percent} %", movement.Percent >= 70 ? Sheet.Bad : Sheet.Warning, movement.Percent));
        }

        lines.Add(new(LineKind.Row, "Einwohner", $"{Texts.Whole(province.Population / 1000.0)} Tsd., {Texts.Growth(province.Growth)}"));
        lines.Add(new(LineKind.Row, "Fläche", $"{Texts.Whole(province.Definition.AreaSquareKilometres)} km²"));
        lines.Add(new(LineKind.Row, "Fabriken", $"{province.Industry} von höchstens {province.MaxIndustry}"));
        if (province.DamagePercent > 0)
        {
            lines.Add(new(LineKind.Meter, "Durch Bomben ausgefallen", $"{province.DamagePercent} %", Sheet.Bad, province.DamagePercent));
        }

        if (province.FalloutPercent > 0)
        {
            lines.Add(new(LineKind.Meter, "Verstrahlt", $"{province.FalloutPercent} %", Sheet.Bad, province.FalloutPercent));
        }

        var strike = new LaunchNuclearStrike(session.Player, id, 1);
        var canStrike = session.CheckNuclear(strike) == CommandResult.Accepted;
        if (canStrike)
        {
            lines.Add(new(LineKind.Row, "Atomwaffe kommt durch", $"zu {session.GetStrikeChance(session.Player, id)} %"));
            var answer = session.GetNuclear(province.Controller).Force.Warheads;
            _warning = answer > 0 ? $"Wirklich? {Name(province.Controller)} hat {Texts.Whole(answer)} Sprengköpfe" : "Wirklich eine Atomwaffe einsetzen?";
        }

        if (province.Terrain is { } terrain)
        {
            lines.Add(new(LineKind.Row, "Gelände", $"{terrain.Name}, {Texts.Ground(province.Ground)}", province.Weather is null ? null : Sheet.Warning));
            lines.Add(new(LineKind.Row, "Festung", province.Fortification == 0 ? "keine" : $"Stufe {province.Fortification} von {province.MaxFortification}"));
            if (province.Rivers.Count > 0)
            {
                lines.Add(new(LineKind.Row, "Großer Fluss vor", Texts.Names(province.Rivers.Select(river => session.GetProvince(river).Definition.Name), 3)));
            }

            if (province.AttackPenalty > 0)
            {
                lines.Add(new(LineKind.Meter, "Schutz vor Angriffen", $"{province.AttackPenalty} %", Sheet.Good, province.AttackPenalty));
            }
        }

        lines.Add(new(LineKind.Row, "Flugplätze", $"{province.WingCount} von {province.MaxWings} Geschwadern"));
        if (province.Definition.Deposits.Count > 0)
        {
            lines.Add(new(LineKind.Row, "Förderung am Tag", DescribeDeposits(country, province.Definition)));
        }

        _sheet.Show(lines);
        GameCommand[] buildings =
        [
            .. session.CanBuildFactory(id) ? new GameCommand[] { new BuildFactory(session.Player, id) } : [],
            .. session.CanFortify(id) ? new GameCommand[] { new BuildFortification(session.Player, id) } : [],
        ];
        ShowActions(session, [.. buildings.Length > 0 ? buildings : session.GetDiplomaticOptions(province.Owner), .. session.GetWishesFor(id), .. canStrike ? new[] { strike } : []]);
        Show();
    }

    /// <summary>Fills and shows the panel with a sea zone.</summary>
    public void ShowSeaZone(GameSession session, SeaZoneId id)
    {
        var zone = session.GetSeaZone(id);
        var player = session.GetCountry(session.Player);
        var harbours = zone.Definition.Coasts.Select(session.GetProvince).Where(province => province.Controller == session.Player)
            .Select(province => province.Definition.Name).ToArray();
        _title.Show(zone.Definition.Name);
        List<SheetLine> lines =
        [
            zone.IsClosed
                ? new(LineKind.Text, "Feindliche Schiffe sind hier stärker. Handel und Nachschub kommen nicht durch, Transporter werden angegriffen.", Color: Sheet.Bad)
                : new(LineKind.Text, "Für deine Schiffe offen.", Color: Sheet.Good),
        ];
        if (zone.ClosedLinks.Count > 0)
        {
            lines.Add(new(LineKind.Row, "Für dich gesperrt", string.Join(", ", zone.ClosedLinks.Select(link => session.GetName(link))), Sheet.Warning));
        }

        lines.AddRange(DescribeBattle(session, new(id), other => session.GetCountry(other).Definition.Name));
        lines.AddRange(
        [
            new(LineKind.Section, "Geschwader"),
            new(LineKind.Row, "Eigene und verbündete", $"{zone.FriendlySquadrons}"),
            new(LineKind.Row, "Feindliche", $"{zone.HostileSquadrons}", zone.HostileSquadrons > 0 ? Sheet.Bad : null),
            new(LineKind.Section, "Küsten und Transport"),
            new(LineKind.Row, "Eigene Küsten", harbours.Length == 0 ? "keine" : Texts.Names(harbours)),
            new(LineKind.Row, "Freie Transporter", $"für {player.FreeTransports} von {player.Transports} Divisionen"),
        ]);
        _sheet.Show(lines);
        _country = null;
        ShowActions(session, []);
        Show();
    }

    /// <summary>Who fights here, how it stands and what tactics add.</summary>
    private static IEnumerable<SheetLine> DescribeBattle(GameSession session, PlaceId place, Func<CountryId, string> name)
    {
        foreach (var battle in session.Battles.Where(battle => battle.Place == place))
        {
            yield return new(LineKind.Section, $"Schlacht: {session.GetName(place)}");
            yield return new(LineKind.Row, "Im Kampf", $"{battle.AttackerCount} gegen {battle.DefenderCount}");
            yield return new(
                LineKind.Meter, $"Aussicht: {name(battle.Attacker)}", $"{battle.AttackerSharePercent} %", Sheet.Warning, battle.AttackerSharePercent);
            if (battle.AttackerTactics > 0)
            {
                yield return new(LineKind.Row, $"Taktik: {name(battle.Attacker)}", $"+{battle.AttackerTactics} % Angriff");
            }

            if (battle.DefenderTactics > 0)
            {
                yield return new(LineKind.Row, $"Taktik: {name(battle.Defender)}", $"+{battle.DefenderTactics} % Abwehr");
            }
        }
    }

    private static string DescribeDeposits(CountryInfo country, ProvinceDefinition province) =>
        string.Join(", ", province.Deposits.Select(deposit =>
            $"{deposit.Amount} {country.Economy.Goods.First(good => good.Definition.Id == deposit.Good).Definition.Name}"));

    /// <summary>What the country thinks of the player, with the most important reasons, and whom it sees as its rival.</summary>
    private static IEnumerable<SheetLine> DescribeAttitude(GameSession session, CountryId id, Func<CountryId, string> name)
    {
        if (id != session.Player)
        {
            var relation = session.GetRelation(id, session.Player);
            yield return new(LineKind.Row, "Haltung zu dir", Texts.Relation(relation.Points), Texts.RelationColor(relation.Points));
            foreach (var reason in relation.Reasons.Take(MostReasons))
            {
                yield return new(LineKind.Row, $"   {Texts.Reason(reason.Kind)}", Texts.Signed(reason.Points), reason.Points < 0 ? Sheet.Bad : Sheet.Good);
            }
        }

        if (session.GetRival(id) is { } rival)
        {
            yield return new(LineKind.Row, "Rivale", name(rival), Sheet.Warning);
        }
    }

    /// <summary>On whom the country depends, or who depends on it.</summary>
    private static IEnumerable<SheetLine> DescribeDependence(GameSession session, CountryId id, Func<CountryId, string> name)
    {
        foreach (var dependency in session.Dependencies.Where(dependency => dependency.Subject == id))
        {
            yield return new(LineKind.Row, "Abhängig von",
                $"{name(dependency.Overlord)}, selbstständig zu {dependency.Autonomy * 100 / Dependency.Full} %", Sheet.Warning);
        }

        CountryId[] subjects = [.. session.Dependencies.Where(dependency => dependency.Overlord == id).Select(dependency => dependency.Subject)];
        if (subjects.Length > 0)
        {
            yield return new(LineKind.Row, "Abhängige Länder", Texts.Names(subjects.Select(name)));
        }
    }

    /// <summary>What nuclear weapons the country has, and what the player has to expect from an attack.</summary>
    private static IEnumerable<SheetLine> DescribeNuclear(GameSession session, CountryId id, Func<CountryId, string> name)
    {
        if (session.GetNuclear(id).Force.Warheads is > 0 and var warheads)
        {
            yield return new(LineKind.Row, "Atomwaffen", $"{Texts.Whole(warheads)} Sprengköpfe");
        }

        if (id != session.Player && session.GetDeterrence(id, session.Player) is { Warheads: > 0 } answer)
        {
            yield return new(LineKind.Row, "Gegenschlag bei Krieg", $"etwa {Texts.Whole(answer.Warheads)} Sprengköpfe", Sheet.Bad);
            if (answer.Protectors.Any(protector => protector != id))
            {
                yield return new(LineKind.Row, "   davon von", Texts.Names(answer.Protectors.Select(name)), Sheet.Bad);
            }
        }
    }

    private static IEnumerable<SheetLine> DescribeTreaties(CountryInfo country, Func<CountryId, string> name, GameTime now)
    {
        var id = country.Definition.Id;
        return new (string Title, Func<Treaty, bool> Filter)[]
        {
            ("Verbündet mit", treaty => treaty.Kind == TreatyKind.Alliance),
            ("Garantiert", treaty => treaty.Kind == TreatyKind.Guarantee && treaty.First == id),
            ("Garantiert von", treaty => treaty.Kind == TreatyKind.Guarantee && treaty.Second == id),
            ("Nichtangriffspakt", treaty => treaty.Kind == TreatyKind.NonAggression),
        }.Select(entry => new SheetLine(LineKind.Row, entry.Title, Texts.Names(country.Treaties.Where(entry.Filter).Select(Describe))))
            .Where(line => line.Value.Length > 0);

        string Describe(Treaty treaty) => name(treaty.First == id ? treaty.Second : treaty.First)
            + (treaty.Until is { } until && until.HoursSinceStart - now.HoursSinceStart <= NoticeHours ? $" (bis {Texts.Date(until)})" : string.Empty);
    }

    /// <summary>
    /// Keeps the buttons as long as the choice stays the same. A button that is replaced between pressing and releasing
    /// the mouse would swallow the click.
    /// </summary>
    private void ShowActions(GameSession session, GameCommand[] commands)
    {
        if (!_commands.SequenceEqual(commands))
        {
            _commands.Clear();
            _commands.AddRange(commands);
            _confirming = null;
            foreach (var button in _buttons.GetChildren())
            {
                _buttons.RemoveChild(button);
                button.QueueFree();
            }

            foreach (var command in commands)
            {
                Texts.AddButton(_buttons, Title(session, command), () => Choose(command));
            }
        }

        ShowConfirmation();
    }

    private static string Title(GameSession session, GameCommand command) => command is MakeWish { Kind: WishKind.Landing } landing
        ? $"Mit {Phrases.Dative(session.GetCountry(landing.Target).Definition)} gemeinsam landen"
        : Texts.Action(command);

    private void ShowConfirmation()
    {
        for (var i = 0; i < _commands.Count; i++)
        {
            if (NeedsConfirmation(_commands[i]))
            {
                _buttons.GetChild<Button>(i).Text = _commands[i] != _confirming ? Texts.Action(_commands[i])
                    : _commands[i] is DeclareWar ? "Wirklich Krieg erklären?" : _warning;
            }
        }
    }

    /// <summary>Neither a war nor a nuclear strike can be taken back, so one click is not enough.</summary>
    private static bool NeedsConfirmation(GameCommand command) => command is DeclareWar or LaunchNuclearStrike;

    private void Choose(GameCommand command)
    {
        if (NeedsConfirmation(command) && command != _confirming)
        {
            _confirming = command;
            ShowConfirmation();
            return;
        }

        _confirming = null;
        ActionChosen?.Invoke(command);
    }
}
