using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Lists the selected divisions with their state and gives orders to their army group.</summary>
public partial class UnitPanel : PanelContainer
{
    private const int MaxLines = 4;

    private RichTextLabel _text = null!;
    private Button _stop = null!;
    private Button _form = null!;
    private VBoxContainer _groupBox = null!;
    private Label _groupText = null!;
    private OptionButton _target = null!;
    private CountryId[] _targets = [];
    private ArmyGroupId? _group;

    /// <summary>Raised when the player stops the selected divisions.</summary>
    public event Action? StopPressed;

    /// <summary>Raised when the player forms an army group from the selected divisions.</summary>
    public event Action? GroupRequested;

    /// <summary>Raised when the player dissolves the army group.</summary>
    public event Action<ArmyGroupId>? GroupDissolved;

    /// <summary>Raised when the player gives the army group an order.</summary>
    public event Action<ArmyGroupId, ArmyGroupOrder, CountryId>? GroupOrdered;

    public override void _Ready()
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        AddChild(column);
        _text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, CustomMinimumSize = new Vector2(380, 0) };
        column.AddChild(_text);
        var row = new HBoxContainer();
        column.AddChild(row);
        _stop = Texts.AddButton(row, "Anhalten", () => StopPressed?.Invoke());
        _form = Texts.AddButton(row, "Heeresgruppe bilden", () => GroupRequested?.Invoke());

        _groupBox = new VBoxContainer();
        column.AddChild(_groupBox);
        _groupText = new Label();
        _groupBox.AddChild(_groupText);
        _target = new OptionButton { FocusMode = FocusModeEnum.None };
        _groupBox.AddChild(_target);
        var orders = new HBoxContainer();
        _groupBox.AddChild(orders);
        Texts.AddButton(orders, "Front halten", () => Order(ArmyGroupOrder.Hold), "Verteilt die Divisionen an der Grenze");
        Texts.AddButton(orders, "Angreifen", () => Order(ArmyGroupOrder.Attack), "Greift überall an, wo die Gruppe stärker ist, sobald Krieg ist");
        Texts.AddButton(orders, "Auflösen", () => GroupDissolved?.Invoke(_group!.Value));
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
        var hasShips = divisions.Any(division => division.Type.IsNaval);
        var lines = divisions.Take(MaxLines).Select(division => $"[b]{division.Name}[/b]\n{Describe(session, division)}");
        var title = divisions.Count == 1
            ? $"{divisions[0].Type.Name}, {divisions[0].Type.KilometresPerDay} km am Tag"
            : divisions.All(division => division.Type.IsNaval) ? $"{divisions.Count} Geschwader" : $"{divisions.Count} Verbände";
        var rest = divisions.Count > MaxLines ? $"\n\nund {divisions.Count - MaxLines} weitere" : string.Empty;
        var help = own ? $"\n\n[color=#a8b0b8]{(hasShips ? "Rechtsklick auf ein Seegebiet: dorthin fahren" : "Rechtsklick auf eine Provinz: marschieren, übersetzen oder angreifen")}[/color]" : string.Empty;
        _text.Text = $"[font_size=20][b]{title}[/b][/font_size]\n\n{string.Join('\n', lines)}{rest}{help}";
        _stop.Visible = own && divisions.Any(division => division.Path.Count > 0 && (division.Type.IsNaval || !division.Location.IsSea));

        var group = divisions[0].ArmyGroup;
        var isGroup = own && group is not null && divisions.All(division => division.ArmyGroup == group);
        _form.Visible = own && !isGroup && !hasShips;
        _groupBox.Visible = isGroup;
        if (isGroup)
        {
            RefreshGroup(session, session.ArmyGroups.First(info => info.Id == group));
        }
    }

    private void RefreshGroup(GameSession session, ArmyGroupInfo group)
    {
        _groupText.Text = CountryPanel.Describe(session, group);
        CountryId[] targets = [.. session.GetNeighbours(session.Player)
            .Concat(session.GetCountry(session.Player).Enemies)
            .Distinct()
            .OrderByDescending(country => session.IsAtWar(session.Player, country))
            .ThenBy(country => session.GetCountry(country).Definition.Name, StringComparer.Ordinal)];
        if (_group == group.Id && _targets.SequenceEqual(targets))
        {
            return;
        }

        // Filled only when something changed, otherwise the open list would jump back all the time.
        _group = group.Id;
        _targets = targets;
        _target.Clear();
        foreach (var country in targets)
        {
            _target.AddItem($"Gegen {session.GetCountry(country).Definition.Name}");
        }

        if (group.Target is { } current && Array.IndexOf(targets, current) is >= 0 and var index)
        {
            _target.Select(index);
        }
    }

    private void Order(ArmyGroupOrder order)
    {
        if (_target.Selected >= 0 && _target.Selected < _targets.Length)
        {
            GroupOrdered?.Invoke(_group!.Value, order, _targets[_target.Selected]);
        }
    }

    private static string Describe(GameSession session, DivisionInfo division)
    {
        string Name(PlaceId place) => session.GetName(place);
        var condition = $"Stärke {Texts.Percent(division.Strength)}, Organisation {Texts.Percent(division.Organisation)}, "
            + $"Versorgung {division.SupplyPercent}";
        if (division.IsRetreating)
        {
            return $"Rückzug nach {Name(division.Path[0])}\n{condition}";
        }

        if (division.Path.Count == 0)
        {
            var state = division.Type.IsNaval
                ? division.IsFighting ? "Seegefecht:" : "Seegebiet:"
                : division.IsFighting ? "Verteidigt" : "Steht in";
            return $"{state} {Name(division.Location)}\n{condition}";
        }

        if (division.IsFighting && division.Path[0].Province is { } target && session.IsAtWar(division.Owner, session.GetProvince(target).Controller))
        {
            return $"{(division.Location.IsSea ? "Landet in" : "Greift an:")} {Name(division.Path[0])}\n{condition}";
        }

        var arrival = session.CurrentTime.ToDateTime().AddHours(division.HoursToTarget);
        var ship = division.Location.IsSea && !division.Type.IsNaval ? "Auf See: " : string.Empty;
        return $"{ship}Nach {Name(division.Path[^1])}, Ankunft {arrival:dd.MM.yyyy HH} Uhr\n{condition}";
    }
}
