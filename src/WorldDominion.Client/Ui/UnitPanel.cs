using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Lists the selected divisions with their state and gives orders to their army group.</summary>
public partial class UnitPanel : PanelContainer
{
    private const int MaxLines = 4;
    private const int FullSupply = 100;

    private const float Width = 308;
    private const float PictureHeight = 88;

    private TitleBar _title = null!;
    private Sheet _sheet = null!;
    private TextureRect _picture = null!;
    private TextureRect _field = null!;
    private Texture2D[] _fields = [];
    private Label _help = null!;
    private GridContainer _missions = null!;
    private HBoxContainer _kinds = null!;
    private readonly Dictionary<UnitSymbol, Button> _kindButtons = [];
    private readonly Dictionary<AirMission, Button> _missionButtons = [];
    private Button _stop = null!;
    private Button _form = null!;
    private VBoxContainer _groupBox = null!;
    private Label _groupText = null!;
    private OptionButton _target = null!;
    private CountryId[] _targets = [];
    private ArmyGroupId? _group;

    /// <summary>Raised when the player stops the selected divisions.</summary>
    public event Action? StopPressed;

    /// <summary>Raised when the player gives the selected wings a mission.</summary>
    public event Action<AirMission>? MissionChosen;

    /// <summary>Raised when the player wants to keep only one kind of aircraft selected.</summary>
    public event Action<UnitSymbol>? KindChosen;

    /// <summary>Raised when the player forms an army group from the selected divisions.</summary>
    public event Action? GroupRequested;

    /// <summary>Raised when the player dissolves the army group.</summary>
    public event Action<ArmyGroupId>? GroupDissolved;

    /// <summary>Raised when the player gives the army group an order.</summary>
    public event Action<ArmyGroupId, ArmyGroupOrder, CountryId>? GroupOrdered;

    public override void _Ready()
    {
        (_title, var column) = TitleBar.AddTo(this);

        // A single unit is shown large on the ground it stands on.
        _fields = [CreateField("5b8052", "1b301d"), CreateField("4684ae", "102e4a"), CreateField("a8564a", "3c1512")];
        _field = new TextureRect
        {
            CustomMinimumSize = new Vector2(Width, PictureHeight),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        column.AddChild(_field);
        _picture = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps,
        };
        _picture.SetAnchorsPreset(LayoutPreset.FullRect);
        _field.AddChild(_picture);
        _sheet = new Sheet(Width);
        column.AddChild(_sheet);
        _help = new Label
        {
            ThemeTypeVariation = "NoteLabel",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(Width, 0),
        };
        column.AddChild(_help);
        _kinds = new HBoxContainer();
        column.AddChild(_kinds);
        foreach (var (symbol, name) in new[]
        {
            (UnitSymbol.Fighter, "Nur Jäger"), (UnitSymbol.AttackAircraft, "Nur Schlachtflieger"), (UnitSymbol.Bomber, "Nur Bomber"),
        })
        {
            _kindButtons.Add(symbol, Texts.AddButton(_kinds, name, () => KindChosen?.Invoke(symbol), "Grenzt die Auswahl ein"));
        }

        _missions = new GridContainer { Columns = 2 };
        column.AddChild(_missions);
        foreach (var (mission, help) in new[]
        {
            (AirMission.Superiority, "Fängt feindliche Bomber ab und begleitet eigene"),
            (AirMission.GroundSupport, "Greift feindliche Truppen in Schlachten an"),
            (AirMission.Bombing, "Legt Fabriken des Gegners still"),
            (AirMission.NavalStrike, "Greift feindliche Schiffe und Transporter an"),
            (AirMission.Rest, "Bleibt am Boden und erholt sich"),
        })
        {
            var button = Texts.AddButton(_missions, Texts.Mission(mission), () => MissionChosen?.Invoke(mission), help);
            button.ToggleMode = true;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _missionButtons.Add(mission, button);
        }

        var row = new HBoxContainer();
        column.AddChild(row);
        _stop = Texts.AddButton(row, "Anhalten", () => StopPressed?.Invoke());
        _form = Texts.AddButton(row, "Heeresgruppe bilden", () => GroupRequested?.Invoke());

        _groupBox = new VBoxContainer();
        column.AddChild(_groupBox);
        _groupText = new Label { ThemeTypeVariation = "SectionLabel" };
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
        var areWings = divisions.All(division => division.Type.IsAir);
        var areLand = divisions.All(division => division.Type.IsLand);
        var single = divisions.Count == 1 ? divisions[0] : null;
        _title.Show(
            single?.Name ?? (areWings || divisions.All(division => division.Type.IsNaval) ? $"{divisions.Count} Geschwader" : $"{divisions.Count} Verbände"),
            session.GetCountry(divisions[0].Owner).Definition);
        _field.Visible = single is not null;
        if (single is not null)
        {
            _field.Texture = _fields[single.Type.IsAir ? 2 : single.Location.IsSea ? 1 : 0];
            _picture.Texture = GD.Load<Texture2D>($"res://Art/units/symbol_{single.Type.Symbol}.png");
        }

        var lines = new List<SheetLine>();
        foreach (var division in divisions.Take(MaxLines))
        {
            var (state, isBad) = Describe(session, division);
            if (single is null)
            {
                lines.Add(new(LineKind.Row, division.ShortName, division.Type.IsAir && division.Path.Count == 0 ? Texts.Mission(division.Mission) : state, isBad ? Sheet.Bad : null));
            }
            else
            {
                lines.Add(new(LineKind.Section, division.Type.IsAir
                    ? $"{division.Type.Name}, Reichweite {Texts.Whole(division.Type.Range)} km"
                    : $"{division.Type.Name}, {division.KilometresPerDay} km am Tag"));
                lines.Add(new(LineKind.Text, state, Color: isBad ? Sheet.Bad : null));
                if (division.Origin is { } origin)
                {
                    lines.Add(new(LineKind.Row, "Freiwillige aus", session.GetCountry(origin).Definition.Name, Sheet.Warning));
                }

                lines.Add(new(LineKind.Row, division.Type.IsAir ? "Bomben, Luftkampf" : "Angriff, Abwehr", $"{division.Attack}, {division.Defense}"));
            }

            AddMeter("Stärke", Texts.Percent(division.Strength), Sheet.Warning);
            AddMeter("Organisation", Texts.Percent(division.Organisation), Sheet.Good);
            if (single is not null || division.SupplyPercent < FullSupply)
            {
                AddMeter("Versorgung", division.SupplyPercent, new Color("8fb4c4"));
            }
        }

        if (divisions.Count > MaxLines)
        {
            lines.Add(new(LineKind.Text, $"und {divisions.Count - MaxLines} weitere", Color: Sheet.Muted));
        }

        _sheet.Show(lines);
        _help.Visible = own;
        _help.Text = areWings
            ? "Ziele in Reichweite sucht sich das Geschwader jeden Tag selbst. Rechtsklick auf eine eigene oder verbündete Provinz: dorthin verlegen"
            : !areLand
            ? "Rechtsklick auf ein Seegebiet: dorthin fahren"
            : "Rechtsklick auf eine Provinz: marschieren, übersetzen oder angreifen";
        _stop.Visible = own && divisions.Any(division => division.Path.Count > 0 && (division.Type.IsNaval || !division.Location.IsSea));

        var group = divisions[0].ArmyGroup;
        var isGroup = own && group is not null && divisions.All(division => division.ArmyGroup == group);
        _form.Visible = own && !isGroup && areLand;
        _missions.Visible = own && areWings;
        foreach (var (symbol, button) in _kindButtons)
        {
            button.Visible = divisions.Any(division => division.Type.Symbol == symbol);
        }

        _kinds.Visible = own && areWings && divisions.Select(division => division.Type.Symbol).Distinct().Count() > 1;
        foreach (var (mission, button) in _missionButtons)
        {
            button.SetPressedNoSignal(divisions.All(division => division.Mission == mission));
        }

        _groupBox.Visible = isGroup;
        if (isGroup)
        {
            RefreshGroup(session, session.ArmyGroups.First(info => info.Id == group));
        }

        void AddMeter(string name, int percent, Color color) => lines.Add(new(LineKind.Meter, name, $"{percent}", color, percent));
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

    /// <summary>What a division is doing, and whether that is bad news for it.</summary>
    private static (string Text, bool IsBad) Describe(GameSession session, DivisionInfo division)
    {
        string Name(PlaceId place) => session.GetName(place);
        if (division.IsRetreating)
        {
            return ($"Rückzug nach {Name(division.Path[0])}", true);
        }

        if (division.Path.Count == 0)
        {
            var state = division.Type.IsNaval
                ? division.IsFighting ? "Seegefecht:" : "Seegebiet:"
                : division.Type.IsAir ? $"{Texts.Mission(division.Mission)}, Flugplatz"
                : division.IsFighting ? "Verteidigt" : "Steht in";
            return ($"{state} {Name(division.Location)}", division.IsFighting);
        }

        if (division.IsFighting && division.Path[0].Province is { } target && session.IsAtWar(division.Owner, session.GetProvince(target).Controller))
        {
            return ($"{(division.Location.IsSea ? "Landet in" : "Greift an:")} {Name(division.Path[0])}", true);
        }

        var arrival = session.CurrentTime.ToDateTime().AddHours(division.HoursToTarget);
        var ship = division.Location.IsSea && !division.Type.IsNaval ? "Auf See: " : string.Empty;
        return ($"{ship}Nach {Name(division.Path[^1])}, Ankunft {arrival:dd.MM.yyyy HH} Uhr", false);
    }

    private static GradientTexture2D CreateField(string light, string dark) => new()
    {
        Gradient = new Gradient { Offsets = [0, 1], Colors = [new Color(light), new Color(dark)] },
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.2f),
        FillTo = new Vector2(1, 1),
    };
}
