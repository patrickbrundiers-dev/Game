using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>The player's country: industry, production queue and army groups.</summary>
public partial class CountryPanel : PanelContainer
{
    private readonly List<(Label Text, HBoxContainer Row)> _queue = [];
    private readonly List<Button> _groups = [];
    private ArmyGroupId[] _groupIds = [];
    private Label _economy = null!;
    private VBoxContainer _queueList = null!;
    private VBoxContainer _groupList = null!;
    private GridContainer _types = null!;
    private Label _emptyQueue = null!;
    private Label _emptyGroups = null!;
    private Button _free = null!;

    /// <summary>Raised when the player adds a division to the queue.</summary>
    public event Action<UnitTypeId>? ProductionRequested;

    /// <summary>Raised when the player removes an entry from the queue.</summary>
    public event Action<int>? ProductionCancelled;

    /// <summary>Raised when the player wants to select all divisions without an army group.</summary>
    public event Action? FreeDivisionsChosen;

    /// <summary>Raised when the player wants to select all divisions of an army group.</summary>
    public event Action<ArmyGroupId>? ArmyGroupChosen;

    public override void _Ready()
    {
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(400, 0) };
        column.AddThemeConstantOverride("separation", 8);
        AddChild(column);
        AddTitle(column, "Industrie");
        _economy = new Label();
        column.AddChild(_economy);
        AddTitle(column, "Produktion");
        _types = new GridContainer { Columns = 2 };
        column.AddChild(_types);
        _emptyQueue = new Label { Text = "Nichts in Arbeit. Die Fabriken ersetzen nur Verluste." };
        column.AddChild(_emptyQueue);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 170) };
        column.AddChild(scroll);
        _queueList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_queueList);
        AddTitle(column, "Heeresgruppen");
        _emptyGroups = new Label
        {
            Text = "Keine. Wähle Divisionen mit Umschalt und Klick oder alle freien und bilde eine Heeresgruppe.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        column.AddChild(_emptyGroups);
        _groupList = new VBoxContainer();
        column.AddChild(_groupList);
        _free = Texts.AddButton(column, string.Empty, () => FreeDivisionsChosen?.Invoke());
    }

    /// <summary>Shows the current numbers. Rows are reused, so that a click is never lost while time runs.</summary>
    public void Refresh(GameSession session)
    {
        if (!Visible)
        {
            return;
        }

        var economy = session.GetCountry(session.Player).Economy;
        var free = Math.Max(0, economy.DailyOutput - economy.DailyUpkeep);
        _economy.Text = $"""
            Fabriken: {economy.Industry}
            Leistung am Tag: {Texts.Work(economy.DailyOutput)}
            Unterhalt der Truppen: {Texts.Work(economy.DailyUpkeep)}
            Für Ersatz und neue Divisionen: {Texts.Work(free)}
            """;
        if (_types.GetChildCount() == 0)
        {
            foreach (var type in session.UnitTypes)
            {
                Texts.AddButton(
                    _types,
                    $"+ {type.Name} ({type.Cost})",
                    () => ProductionRequested?.Invoke(type.Id),
                    $"{type.Cost} Fabriktage, Angriff {type.Attack}, Verteidigung {type.Defense}, {type.KilometresPerDay} km am Tag")
                    .SizeFlagsHorizontal = SizeFlags.ExpandFill;
            }
        }

        RefreshQueue(session, economy, free);
        RefreshGroups(session);
    }

    private void RefreshQueue(GameSession session, EconomyInfo economy, long free)
    {
        while (_queue.Count < economy.Queue.Count)
        {
            var index = _queue.Count;
            var row = new HBoxContainer();
            _queueList.AddChild(row);
            var text = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddChild(text);
            Texts.AddButton(row, "×", () => ProductionCancelled?.Invoke(index), "Aus der Warteschlange nehmen");
            _queue.Add((text, row));
        }

        for (var i = 0; i < _queue.Count; i++)
        {
            _queue[i].Row.Visible = i < economy.Queue.Count;
            if (i < economy.Queue.Count)
            {
                var item = economy.Queue[i];
                var type = session.UnitTypes.First(type => type.Id == item.Type);
                var cost = type.Cost * 1000L;
                var days = i == 0 && free > 0 ? $", noch etwa {(cost - item.Progress + free - 1) / free} Tage" : string.Empty;
                _queue[i].Text.Text = $"{type.DivisionName}: {item.Progress * 100 / cost} %{days}";
            }
        }

        _emptyQueue.Visible = economy.Queue.Count == 0;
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
        var free = session.Divisions.Count(division => division.Owner == session.Player && division.ArmyGroup is null);
        _free.Text = $"Alle freien Divisionen auswählen ({free})";
        _free.Visible = free > 0;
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

    private static void AddTitle(VBoxContainer column, string text)
    {
        var title = new Label { Text = text };
        title.AddThemeFontSizeOverride("font_size", 20);
        column.AddChild(title);
    }
}
