using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>The player's country: economy, production and army groups, each on a page of its own.</summary>
public partial class CountryPanel : PanelContainer
{
    private static readonly (EconomyMode Mode, string Name, string Help)[] Modes =
    [
        (EconomyMode.Peace, "Frieden", "25 % der Fabriken arbeiten für den Staat, die übrigen bringen Geld"),
        (EconomyMode.Rearmament, "Aufrüstung", "50 % der Fabriken arbeiten für den Staat, mehr Rekruten"),
        (EconomyMode.War, "Kriegswirtschaft", "80 % der Fabriken arbeiten für den Staat. Nur im Krieg möglich"),
    ];

    private const float PageWidth = 700;
    private const int MostOpponents = 6;
    private const int MostFriends = 5;
    private const int MostRestive = 5;

    private readonly List<(Label Text, HBoxContainer Row)> _queue = [];
    private readonly List<(Label Text, HBoxContainer Row)> _construction = [];
    private readonly List<Button> _groups = [];
    private readonly List<Button> _modes = [];
    private readonly List<GoodRow> _goods = [];
    private ArmyGroupId[] _groupIds = [];
    private TitleBar _title = null!;
    private Sheet _economy = null!;
    private Label _warning = null!;
    private GridContainer _goodTable = null!;
    private Sheet _work = null!;
    private Label _share = null!;
    private VBoxContainer _queueList = null!;
    private VBoxContainer _constructionList = null!;
    private VBoxContainer _groupList = null!;
    private GridContainer _types = null!;
    private Label _emptyQueue = null!;
    private Label _emptyConstruction = null!;
    private Label _emptyGroups = null!;
    private Button _free = null!;
    private Label _modernisation = null!;
    private Sheet _relations = null!;
    private FinancePage _finance = null!;
    private PoliticsPage _politics = null!;
    private EmpirePage _empire = null!;
    private SupportPage _support = null!;
    private NuclearPage _nuclear = null!;
    private WishPage _wishes = null!;
    private UnitTypeId[] _typeIds = [];
    private int _percent;
    private int _modernisationPercent;
    private Label _social = null!;
    private Label _science = null!;
    private int _socialPercent;
    private int _sciencePercent;

    /// <summary>Raised with every economic decision of the player.</summary>
    public event Action<Func<CountryId, GameCommand>>? CommandChosen;

    /// <summary>Raised when the player wants to select all divisions without an army group.</summary>
    public event Action? FreeDivisionsChosen;

    /// <summary>Raised when the player wants to select all divisions of an army group.</summary>
    public event Action<ArmyGroupId>? ArmyGroupChosen;

    public override void _Ready()
    {
        var pages = new TabContainer { CustomMinimumSize = new Vector2(960, 540) };
        pages.GetTabBar().FocusMode = FocusModeEnum.None;
        (_title, var column) = TitleBar.AddTo(this, "Wirtschaft und Heer");
        column.AddChild(pages);
        CreateEconomyPage(AddPage(pages, "Wirtschaft"));
        _finance = new FinancePage(PageWidth, command => CommandChosen?.Invoke(command));
        AddPage(pages, "Finanzen").AddChild(_finance);
        _politics = new PoliticsPage(PageWidth, command => CommandChosen?.Invoke(command));
        AddPage(pages, "Innenpolitik").AddChild(_politics);
        CreateProductionPage(AddPage(pages, "Produktion"));
        CreateArmyPage(AddPage(pages, "Heer"));
        _relations = new Sheet(PageWidth);
        AddPage(pages, "Diplomatie").AddChild(_relations);
        _wishes = new WishPage(PageWidth + 200, command => CommandChosen?.Invoke(command));
        AddScroll(pages, "Absprachen", _wishes);
        _empire = new EmpirePage(PageWidth + 200, command => CommandChosen?.Invoke(command));
        AddScroll(pages, "Reich", _empire);
        _support = new SupportPage(PageWidth + 200, command => CommandChosen?.Invoke(command));
        AddScroll(pages, "Fremde Kriege", _support);
        _nuclear = new NuclearPage(PageWidth + 200, command => CommandChosen?.Invoke(command));
        AddScroll(pages, "Atomwaffen", _nuclear);
    }

    private static void AddScroll(TabContainer pages, string title, Control page)
    {
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill };
        AddPage(pages, title).AddChild(scroll);
        scroll.AddChild(page);
    }

    /// <summary>Shows the current numbers. Rows are reused, so that a click is never lost while time runs.</summary>
    public void Refresh(GameSession session)
    {
        if (!Visible)
        {
            return;
        }

        var economy = session.GetCountry(session.Player).Economy;
        _title.Show("Wirtschaft und Heer", session.GetCountry(session.Player).Definition);
        RefreshEconomy(session, economy);
        _finance.Refresh(session, economy);
        _politics.Refresh(session, session.GetCountry(session.Player));
        RefreshProduction(session, economy);
        RefreshGroups(session);
        RefreshRelations(session);
        _empire.Refresh(session);
        _support.Refresh(session);
        _nuclear.Refresh(session);
        _wishes.Refresh(session);
    }

    private void CreateEconomyPage(VBoxContainer page)
    {
        _economy = new Sheet(PageWidth);
        page.AddChild(_economy);
        AddTitle(page, "Ausrichtung");
        var row = new HBoxContainer();
        page.AddChild(row);
        foreach (var (mode, name, help) in Modes)
        {
            var button = Texts.AddButton(row, name, () => CommandChosen?.Invoke(player => new SetEconomyMode(player, mode)), help);
            button.ToggleMode = true;
            _modes.Add(button);
        }

        AddTitle(page, "Ausgaben für das Land");
        _social = AddShare(page, "Weniger Geld für Soziales", "Mehr Geld für Soziales. Die Bevölkerung wächst dann schneller", steps => ChangeSpending(steps, 0));
        _science = AddShare(page, "Weniger Geld für die Wissenschaft", "Mehr Geld für die Wissenschaft. Die Forschung wird dann schneller", steps => ChangeSpending(0, steps));
        AddTitle(page, "Rohstoffe und Güter");
        _goodTable = new GridContainer { Columns = 7 };
        _goodTable.AddThemeConstantOverride("h_separation", 14);
        page.AddChild(_goodTable);
        foreach (var title in new[] { string.Empty, "Lager", "Förderung", "Bedarf", "Handel", "Einkauf", "Verkauf" })
        {
            _goodTable.AddChild(new Label { Text = title, ThemeTypeVariation = "NoteLabel", HorizontalAlignment = HorizontalAlignment.Right });
        }

        _warning = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Modulate = Sheet.Bad,
        };
        page.AddChild(_warning);
    }

    private void CreateProductionPage(VBoxContainer page)
    {
        _work = new Sheet(PageWidth);
        page.AddChild(_work);
        AddTitle(page, "Neue Divisionen, Schiffe und Flugzeuge");
        _types = new GridContainer { Columns = 2 };
        page.AddChild(_types);
        _modernisation = AddShare(
            page, "Weniger Arbeit für neue Ausrüstung", "Alte Divisionen bekommen schneller neue Ausrüstung", ChangeModernisation);
        (_emptyQueue, _queueList) = AddList(page, "Nichts in Arbeit. Die Fabriken ersetzen nur Verluste.", 78);
        AddTitle(page, "Fabriken und Festungen im Bau");
        (_emptyConstruction, _constructionList) = AddList(page, "Nichts im Bau. Wähle eine eigene Provinz und dort „Fabrik bauen“ oder „Festung ausbauen“.", 52);
        _share = AddShare(page, "Mehr Arbeit für Divisionen", "Mehr Arbeit für Bauten", ChangeShare);
    }

    private static Label AddShare(VBoxContainer page, string lessHelp, string moreHelp, Action<int> change)
    {
        var row = new HBoxContainer();
        page.AddChild(row);
        Texts.AddButton(row, "−", () => change(-1), lessHelp);
        var label = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Center };
        row.AddChild(label);
        Texts.AddButton(row, "+", () => change(1), moreHelp);
        return label;
    }

    private void CreateArmyPage(VBoxContainer page)
    {
        _emptyGroups = new Label
        {
            Text = "Keine. Wähle Divisionen mit Umschalt und Klick oder alle freien und bilde eine Heeresgruppe.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        page.AddChild(_emptyGroups);
        _groupList = new VBoxContainer();
        page.AddChild(_groupList);
        _free = Texts.AddButton(page, string.Empty, () => FreeDivisionsChosen?.Invoke());
    }

    private void ChangeShare(int steps) =>
        CommandChosen?.Invoke(player => new SetConstructionShare(player, Math.Clamp(_percent + (steps * 10), 0, 100)));

    private void ChangeModernisation(int steps) =>
        CommandChosen?.Invoke(player => new SetModernisationShare(player, Math.Clamp(_modernisationPercent + (steps * 5), 0, 100)));

    private void ChangeSpending(int social, int science) =>
        CommandChosen?.Invoke(player => new SetSpending(
            player, Math.Clamp(_socialPercent + (social * 5), 0, 100), Math.Clamp(_sciencePercent + (science * 5), 0, 100)));

    private void RefreshEconomy(GameSession session, EconomyInfo economy)
    {
        var budget = economy.Budget;
        _economy.Show(
        [
            new(LineKind.Row, "Einwohner", $"{Texts.Millions(economy.Population)}, {Texts.Growth(economy.Growth)}"),
            new(LineKind.Row, "Rekruten", Texts.Whole(economy.Recruits)),
            new(LineKind.Row, "Fabriken", $"{economy.Industry}, davon {Texts.Work(economy.DailyOutput)} für den Staat"),
            new(LineKind.Row, "Kasse", Texts.Thousandths(economy.Money)),
            new(LineKind.Row, "Einnahmen am Tag", $"{Texts.Work(budget.Taxes)} Steuern, {Texts.Work(budget.Exports)} Verkauf", Sheet.Good),
            new(LineKind.Row, "Ausgaben am Tag", $"{Texts.Work(budget.Pay)} Sold, {Texts.Work(budget.Imports)} Einkauf, {Texts.Work(budget.Social + budget.Science)} fürs Land", Sheet.Bad),
            .. budget.Interest == 0
                ? Array.Empty<SheetLine>()
                : [new(LineKind.Row, "Zinsen für Schulden am Tag", Texts.Work(budget.Interest), Sheet.Bad)],
            .. economy.Finance is not { LostPercent: > 0 } crisis
                ? Array.Empty<SheetLine>()
                : [new(LineKind.Row, "Wirtschaftskrise", $"−{crisis.LostPercent} % Leistung der Fabriken", Sheet.Bad)],
            .. budget.DomesticPolicy == 0
                ? Array.Empty<SheetLine>()
                : [new(LineKind.Row, "Innenpolitik am Tag", Texts.Work(budget.DomesticPolicy), Sheet.Bad)],
            .. budget.Reparations == 0
                ? Array.Empty<SheetLine>()
                : [new(LineKind.Row, "Zahlungen besiegter und abhängiger Länder", Texts.Work(budget.Reparations), budget.Reparations > 0 ? Sheet.Good : Sheet.Bad)],
            .. budget.Support == 0
                ? Array.Empty<SheetLine>()
                : [new(LineKind.Row, "Geldhilfe für Kriege am Tag", Texts.Work(budget.Support), budget.Support > 0 ? Sheet.Good : Sheet.Bad)],
            .. session.GetTemporaryImprovements(session.Player).Select(entry => new SheetLine(
                LineKind.Row,
                $"{EventTexts.Improvement(entry.Kind)} bis {Texts.Date(entry.Until)}",
                $"{Texts.Signed(entry.Percent)} %",
                entry.Percent > 0 ? Sheet.Good : Sheet.Bad)),
        ]);
        (_socialPercent, _sciencePercent) = (economy.Social.Percent, economy.Science.Percent);
        _social.Text = $"Soziales: {_socialPercent} % der Einnahmen, wirkt zu {economy.Social.LevelPercent} % ({Texts.Growth(economy.Social.Effect)})";
        _science.Text = $"Wissenschaft: {_sciencePercent} % der Einnahmen, wirkt zu {economy.Science.LevelPercent} % (Forschung +{economy.Science.Effect} %)";
        for (var i = 0; i < Modes.Length; i++)
        {
            var mode = Modes[i].Mode;
            _modes[i].SetPressedNoSignal(economy.Mode == mode);
            _modes[i].MouseFilter = economy.Mode == mode ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
            _modes[i].Disabled = economy.Mode != mode
                && (mode == EconomyMode.War
                    ? session.GetCountry(session.Player).Enemies.Count == 0
                    : session.CurrentTime < economy.NextModeChange);
        }

        while (_goods.Count < economy.Goods.Count)
        {
            _goods.Add(new GoodRow(_goodTable, economy.Goods[_goods.Count].Definition, command => CommandChosen?.Invoke(command)));
        }

        for (var i = 0; i < _goods.Count; i++)
        {
            _goods[i].Refresh(economy.Goods[i]);
        }

        var shortage = economy.Goods.FirstOrDefault(good => good.Definition.Id == economy.Shortage)?.Definition.Name;
        _warning.Text = string.Join('\n', new[]
        {
            shortage is null ? null : $"Es fehlt {shortage}. Fabriken stehen still.",
            economy.LacksFuel ? "Treibstoff fehlt. Panzer, Schiffe und Flugzeuge kämpfen nur mit halber Kraft." : null,
        }.OfType<string>());
        _warning.Visible = _warning.Text.Length > 0;
    }

    private void RefreshProduction(GameSession session, EconomyInfo economy)
    {
        var free = Math.Max(0, economy.DailyOutput - economy.DailyUpkeep);
        var country = session.GetCountry(session.Player);
        _work.Show(
        [
            new(LineKind.Row, "Leistung für den Staat", $"{Texts.Work(economy.DailyOutput)} Fabriktage am Tag"),
            new(LineKind.Row, "Davon Unterhalt der Truppen", Texts.Work(economy.DailyUpkeep)),
            new(LineKind.Row, "Transporter", $"für {country.Transports} Divisionen, davon frei: {country.FreeTransports}"),
            .. session.GetArmyLimit(session.Player) is { } limit
                ? [new(LineKind.Row, "Friedensvertrag", $"höchstens {limit} Divisionen, nur zu Fuß", Sheet.Warning)]
                : Array.Empty<SheetLine>(),
        ]);

        // Whatever has a successor that the country can raise is out of date.
        UnitTypeDefinition[] types = [.. session.UnitTypes.Where(type =>
            session.CanRaise(type.Id) && !(type.Successor is { } next && session.CanRaise(next)))
            .OrderBy(type => type.IsAir ? 2 : type.IsNaval ? 1 : 0)];
        if (!types.Select(type => type.Id).SequenceEqual(_typeIds))
        {
            _typeIds = [.. types.Select(type => type.Id)];
            foreach (var button in _types.GetChildren())
            {
                _types.RemoveChild(button);
                button.QueueFree();
            }

            foreach (var type in types)
            {
                var goods = string.Join(", ", type.Equipment.Select(entry =>
                    $"{entry.Amount} {economy.Goods.First(good => good.Definition.Id == entry.Good).Definition.Name}"));
                Texts.AddButton(
                    _types,
                    $"+ {type.Name} ({Texts.Whole(session.GetWork(type.Id) / 1000.0)})",
                    () => CommandChosen?.Invoke(player => new ProduceDivision(player, type.Id)),
                    $"{Texts.Whole(session.GetWork(type.Id) / 1000.0)} Fabriktage mit Ausrüstung ({goods}), {Texts.Whole(type.Soldiers)} Soldaten\n"
                        + (type.IsAir
                            ? $"Bomben {type.Attack}, Luftkampf {type.Defense}, Reichweite {Texts.Whole(type.Range)} km"
                            : $"Angriff {type.Attack}, Verteidigung {type.Defense}, {type.KilometresPerDay} km am Tag"))
                    .SizeFlagsHorizontal = SizeFlags.ExpandFill;
            }
        }

        _modernisationPercent = economy.ModernisationPercent;
        _modernisation.Text = $"Anteil für neue Ausrüstung: {_modernisationPercent} %"
            + (economy.Outdated == 0 ? ", alles auf dem Stand" : $", veraltet: {economy.Outdated}");
        _percent = economy.ConstructionPercent;
        _share.Text = $"Anteil für Bauten, wenn beides ansteht: {_percent} %";
        var forBuildings = economy.Construction.Count == 0 ? 0 : economy.Queue.Count == 0 ? free : free * _percent / 100;
        RefreshList(_queue, _queueList, economy.Queue.Count, index => new CancelProduction(session.Player, index), i =>
        {
            var type = session.UnitTypes.First(type => type.Id == economy.Queue[i].Type);
            return $"{type.DivisionName}: {Describe(economy.Queue[i].Progress, type.Cost, session.GetWork(type.Id), i == 0 ? free - forBuildings : 0)}";
        });
        RefreshList(_construction, _constructionList, economy.Construction.Count, index => new CancelConstruction(session.Player, index), i =>
        {
            var item = economy.Construction[i];
            var name = session.GetProvince(item.Province).Definition.Name;
            var daily = i == 0 ? forBuildings : 0;
            return item.IsFortification
                ? $"Festung {name}: {Describe(item.Progress, session.FortificationCost, session.FortificationWork, daily)}"
                : $"Fabrik {name}: {Describe(item.Progress, session.FactoryCost, session.FactoryWork, daily)}";
        });
        _emptyQueue.Visible = economy.Queue.Count == 0;
        _emptyConstruction.Visible = economy.Construction.Count == 0;
    }

    /// <summary>Progress in percent and, if work goes into it, the days left. Shortages can make it take longer.</summary>
    private static string Describe(long progress, int cost, long fullWork, long daily)
    {
        var total = cost * 1000L;
        var left = fullWork * (total - progress) / total;
        return $"{progress * 100 / total} %{(daily > 0 ? $", noch etwa {(left + daily - 1) / daily} Tage" : string.Empty)}";
    }

    private void RefreshList(
        List<(Label Text, HBoxContainer Row)> rows, VBoxContainer list, int count, Func<int, GameCommand> cancel, Func<int, string> describe)
    {
        while (rows.Count < count)
        {
            var index = rows.Count;
            var row = new HBoxContainer();
            list.AddChild(row);
            var text = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddChild(text);
            Texts.AddButton(row, "×", () => CommandChosen?.Invoke(_ => cancel(index)), "Aus der Warteschlange nehmen");
            rows.Add((text, row));
        }

        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].Row.Visible = i < count;
            if (i < count)
            {
                rows[i].Text.Text = describe(i);
            }
        }
    }

    private void RefreshGroups(GameSession session)
    {
        ArmyGroupInfo[] groups = [.. session.ArmyGroups.Where(group => group.Owner == session.Player)];
        _groupIds = [.. groups.Select(group => group.Id)];
        while (_groups.Count < groups.Length)
        {
            var index = _groups.Count;
            _groups.Add(Texts.AddButton(
                _groupList, string.Empty, () => ArmyGroupChosen?.Invoke(_groupIds[index]), "Alle Divisionen dieser Heeresgruppe auswählen"));
        }

        for (var i = 0; i < _groups.Count; i++)
        {
            _groups[i].Visible = i < groups.Length;
            if (i < groups.Length)
            {
                _groups[i].Text = $"{Describe(session, groups[i])} ({groups[i].DivisionCount} Div.)";
            }
        }

        _emptyGroups.Visible = groups.Length == 0;
        var free = session.Divisions.Count(division =>
            division.Owner == session.Player && division.ArmyGroup is null && division.Type.IsLand);
        _free.Text = $"Alle freien Divisionen auswählen ({free})";
        _free.Visible = free > 0;
    }

    /// <summary>Who dislikes and who likes the player's country, and where its occupied lands are restive.</summary>
    private void RefreshRelations(GameSession session)
    {
        // What others think of the player counts, because it decides who attacks and who offers an alliance.
        var relations = session.GetRelationsTo(session.Player);
        var rival = session.GetRival(session.Player);
        List<SheetLine> lines =
        [
            new(LineKind.Row, "Dein Rivale", rival is { } id ? session.GetCountry(id).Definition.Name : "keiner", rival is null ? null : Sheet.Warning),
            new(LineKind.Section, "Wer dir feindlich gesinnt ist"),
            .. relations.Where(relation => relation.Points < 0).Take(MostOpponents).Select(Describe),
        ];
        if (lines.Count == 2)
        {
            lines.Add(new(LineKind.Text, "Niemand.", Color: Sheet.Muted));
        }

        lines.Add(new(LineKind.Section, "Wer dir freundlich gesinnt ist"));
        SheetLine[] friends = [.. relations.Where(relation => relation.Points > 0).Reverse().Take(MostFriends).Select(Describe)];
        lines.AddRange(friends.Length > 0 ? friends : [new(LineKind.Text, "Niemand.", Color: Sheet.Muted)]);
        var duties = session.GetCountry(session.Player).Duties;
        if (duties.Count > 0)
        {
            lines.Add(new(LineKind.Section, "Friedensverträge"));
            lines.AddRange(duties.Select(duty => duty.To == session.Player
                ? new SheetLine(LineKind.Row, session.GetCountry(duty.Country).Definition.Name, $"schuldet dir: {Texts.Duty(duty)}", Sheet.Good)
                : new SheetLine(LineKind.Row, session.GetCountry(duty.To).Definition.Name, $"du schuldest: {Texts.Duty(duty)}", Sheet.Bad)));
        }

        UnrestInfo[] restive = [.. session.Unrest.Where(entry => entry.Occupier == session.Player && !entry.IsColony).OrderByDescending(entry => entry.Percent)];
        if (restive.Length > 0)
        {
            lines.Add(new(LineKind.Section, "Unruhe in besetzten Ländern"));
            lines.AddRange(restive.Take(MostRestive).Select(entry => new SheetLine(
                LineKind.Row,
                session.GetCountry(entry.Country).Definition.Name,
                $"{entry.Percent} %, Truppen dort: {entry.Garrison} von {entry.NeededGarrison} nötigen",
                entry.Percent >= 70 ? Sheet.Bad : entry.Garrison >= entry.NeededGarrison ? Sheet.Good : Sheet.Warning)));
            lines.Add(new(LineKind.Text, "Bei 100 % wird das Land unabhängig. Genug Truppen im Land senken die Unruhe.", Color: Sheet.Muted));
        }

        _relations.Show(lines);

        SheetLine Describe(RelationInfo relation) => new(
            LineKind.Row,
            session.GetCountry(relation.Country).Definition.Name,
            $"{string.Join(", ", relation.Reasons.Where(reason => reason.Points < 0 == relation.Points < 0).Take(2).Select(reason => Texts.Reason(reason.Kind)))}  {Texts.Signed(relation.Points)}",
            Texts.RelationColor(relation.Points));
    }

    /// <summary>Name and order of an army group.</summary>
    internal static string Describe(GameSession session, ArmyGroupInfo group)
    {
        var target = group.Target is { } id ? session.GetCountry(id).Definition.Name : string.Empty;
        return $"Heeresgruppe {group.Number}: " + group.Order switch
        {
            ArmyGroupOrder.Hold => $"Front gegen {target} halten",
            ArmyGroupOrder.Attack => $"Angriff auf {target}",
            _ => "ohne Auftrag",
        };
    }

    private static VBoxContainer AddPage(TabContainer pages, string title)
    {
        var margin = new MarginContainer { Name = title };
        foreach (var side in new[] { "margin_top", "margin_left", "margin_right" })
        {
            margin.AddThemeConstantOverride(side, 10);
        }

        pages.AddChild(margin);
        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation", 8);
        margin.AddChild(page);
        return page;
    }

    private static (Label Empty, VBoxContainer List) AddList(VBoxContainer page, string empty, int height)
    {
        var label = new Label { Text = empty, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        page.AddChild(label);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, height) };
        page.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(list);
        return (label, list);
    }

    private static void AddTitle(VBoxContainer column, string text) =>
        Sheet.AddSection(column, text);

    /// <summary>One line of the table of goods.</summary>
    private sealed class GoodRow
    {
        private readonly Label[] _cells = new Label[4];
        private readonly CheckBox? _import;
        private readonly CheckBox? _export;

        public GoodRow(GridContainer table, GoodDefinition good, Action<Func<CountryId, GameCommand>> choose)
        {
            table.AddChild(new Label { Text = good.Name });
            for (var i = 0; i < _cells.Length; i++)
            {
                _cells[i] = new Label { ThemeTypeVariation = "ValueLabel", HorizontalAlignment = HorizontalAlignment.Right };
                table.AddChild(_cells[i]);
            }

            if (good.Price == 0)
            {
                table.AddChild(new Control());
                table.AddChild(new Control());
                return;
            }

            _import = AddBox($"Bei Bedarf im Ausland kaufen, Preis {good.Price}");
            _export = AddBox($"Überschüsse ins Ausland verkaufen, Preis {good.Price}");

            CheckBox AddBox(string help)
            {
                var box = new CheckBox { FocusMode = FocusModeEnum.None, TooltipText = help };
                box.Pressed += () => choose(player => new SetTrade(player, good.Id, _import!.ButtonPressed, _export!.ButtonPressed));
                table.AddChild(box);
                return box;
            }
        }

        public void Refresh(GoodInfo good)
        {
            _cells[0].Text = Texts.Thousandths(good.Stock);
            _cells[1].Text = good.Definition.IsRaw ? Texts.Work(good.Extraction) : "–";
            _cells[2].Text = Texts.Work(good.Usage);
            _cells[3].Text = good.Definition.Price == 0 ? "–" : (good.Trade > 0 ? "+" : string.Empty) + Texts.Work(good.Trade);
            _import?.SetPressedNoSignal(good.MayImport);
            _export?.SetPressedNoSignal(good.MayExport);
        }
    }
}
