using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>All countries side by side in a table. A click on a heading sorts it, a click on a country shows it on the map.</summary>
public partial class ComparisonPanel : PanelContainer
{
    /// <summary>Room for the bar at the top and the edges of the panel.</summary>
    private const float Reserved = 210;
    private const float MostHeight = 760;
    private const int FlagWidth = 27;

    private const int DebtColumn = 8;
    private const int CrisisColumn = 9;
    private const int SatisfactionColumn = 10;
    private const int HeavyDebt = 90;

    private static readonly (string Title, string Help, int Width, Func<CountryComparison, long> Value)[] Columns =
    [
        ("Provinzen", "Eigene Provinzen", 104, country => country.Provinces),
        ("Einwohner", "In Millionen", 112, country => country.Population),
        ("Fabriken", "Alle Fabriken im Land", 100, country => country.Industry),
        ("Divisionen", "Truppen an Land", 112, country => country.Divisions),
        ("Kampfkraft", "Angriff und Verteidigung aller Divisionen an Land", 118, country => country.Power),
        ("Schiffe", "Geschwader auf See", 90, country => country.Squadrons),
        ("Flugzeuge", "Geschwader in der Luft", 110, country => country.Wings),
        ("Forschung", "Bekannte Technologien", 112, country => country.Technologies),
        ("Schulden", "In Prozent der Leistung eines Jahres", 104, country => country.DebtPercent),
        ("Krise", "Was eine Wirtschaftskrise den Fabriken nimmt, in Prozent", 84, country => country.CrisisLoss),
        ("Zufrieden", "Wie zufrieden die Menschen sind, in Prozent", 112, country => country.Satisfaction ?? 0),
        ("Kriege", "Zahl der Gegner", 84, country => country.Enemies),
    ];

    private readonly Dictionary<CountryId, Texture2D> _flags = [];
    private Tree _table = null!;
    private Label _note = null!;
    private CountryId[] _shown = [];
    private GameSession? _session;
    private GameTime? _updated;
    private int _sortedBy = 3;
    private bool _isReversed;

    /// <summary>Raised with the country that the player wants to see on the map.</summary>
    public event Action<CountryId>? CountryChosen;

    public override void _Ready()
    {
        (_, var column) = TitleBar.AddTo(this, "Länder im Vergleich");
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 16);
        column.AddChild(head);
        _note = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, ThemeTypeVariation = "NoteLabel" };
        head.AddChild(_note);
        Texts.AddButton(head, "Schließen", Hide, "Taste L");
        _table = new Tree
        {
            Columns = Columns.Length + 1,
            ColumnTitlesVisible = true,
            HideRoot = true,
            SelectMode = Tree.SelectModeEnum.Row,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(240 + Columns.Sum(entry => entry.Width) + 36, 0),
        };
        column.AddChild(_table);
        Style(_table);
        _table.SetColumnTitle(0, "Land");
        _table.SetColumnTitleAlignment(0, HorizontalAlignment.Left);
        _table.SetColumnCustomMinimumWidth(0, 240);
        for (var i = 0; i < Columns.Length; i++)
        {
            _table.SetColumnTitleTooltipText(i + 1, Columns[i].Help);
            _table.SetColumnTitleAlignment(i + 1, HorizontalAlignment.Right);
            _table.SetColumnCustomMinimumWidth(i + 1, Columns[i].Width);
            _table.SetColumnExpand(i + 1, false);
        }

        _table.ColumnTitleClicked += (index, _) => SortBy((int)index);
        _table.ItemSelected += () =>
        {
            var country = _shown[_table.GetSelected().GetIndex()];

            // Otherwise a second click on the same country would do nothing.
            _table.CallDeferred(Tree.MethodName.DeselectAll);
            CountryChosen?.Invoke(country);
        };
    }

    /// <summary>Shows the current numbers once a day.</summary>
    public void Refresh(GameSession session)
    {
        if (!Visible)
        {
            _updated = null;
            return;
        }

        if (_session == session && _updated is { } last && last.HoursSinceStart / 24 == session.CurrentTime.HoursSinceStart / 24)
        {
            return;
        }

        (_session, _updated) = (session, session.CurrentTime);
        Fill();
    }

    private void SortBy(int column)
    {
        (_sortedBy, _isReversed) = (column, column == _sortedBy && !_isReversed);
        Fill();
    }

    private void Fill()
    {
        var session = _session!;
        var countries = session.CompareCountries()
            .Select(country => (Values: country, session.GetCountry(country.Country).Definition)).ToArray();
        countries = _sortedBy == 0
            ? [.. countries.OrderBy(entry => entry.Definition.Name, StringComparer.Create(Texts.Numbers, false))]
            : [.. countries.OrderByDescending(entry => Columns[_sortedBy - 1].Value(entry.Values)).ThenBy(entry => entry.Definition.Name, StringComparer.Ordinal)];
        if (_isReversed)
        {
            Array.Reverse(countries);
        }

        for (var i = 0; i <= Columns.Length; i++)
        {
            var title = i == 0 ? "Land" : Columns[i - 1].Title;
            _table.SetColumnTitle(i, i != _sortedBy ? title : $"{title} {(_isReversed == (i == 0) ? "▼" : "▲")}");
        }

        _table.CustomMinimumSize = _table.CustomMinimumSize with { Y = Math.Min(MostHeight, GetViewportRect().Size.Y - Reserved) };
        _shown = [.. countries.Select(entry => entry.Definition.Id)];
        _note.Text = $"{_shown.Length} Länder. Klicke auf eine Überschrift zum Sortieren und auf ein Land, um es auf der Karte zu sehen.";

        // Rows are reused, so that the table stays where the player has scrolled it to.
        var root = _table.GetRoot() ?? _table.CreateItem();
        while (root.GetChildCount() < countries.Length)
        {
            _table.CreateItem(root);
        }

        while (root.GetChildCount() > countries.Length)
        {
            root.GetChild(-1).Free();
        }

        for (var index = 0; index < countries.Length; index++)
        {
            var (values, definition) = countries[index];
            var row = root.GetChild(index);
            row.SetText(0, definition.Name);
            row.SetIcon(0, FlagOf(definition));
            row.SetIconMaxWidth(0, FlagWidth);
            for (var i = 0; i < Columns.Length; i++)
            {
                var value = Columns[i].Value(values);
                row.SetText(i + 1, i == 1 ? Texts.Millions(value) : i is DebtColumn or CrisisColumn or SatisfactionColumn ? $"{value} %" : Texts.Whole(value));
                row.SetTextAlignment(i + 1, HorizontalAlignment.Right);
            }

            row.SetCustomColor(DebtColumn + 1, values.DebtPercent >= HeavyDebt ? Sheet.Bad : values.DebtPercent > 0 ? Sheet.Warning : Sheet.Muted);
            row.SetCustomColor(CrisisColumn + 1, values.CrisisLoss > 0 ? Sheet.Bad : Sheet.Muted);
            row.SetCustomColor(SatisfactionColumn + 1, Texts.SatisfactionColor((values.Satisfaction ?? 0) * 10));
            row.SetCustomColor(Columns.Length, values.Enemies > 0 ? Sheet.Bad : Sheet.Muted);
            for (var i = 0; i <= Columns.Length; i++)
            {
                row.SetCustomBgColor(i, definition.Id == session.Player ? new Color(0.9f, 0.75f, 0.35f, 0.16f) : Colors.Transparent);
            }
        }

    }

    private Texture2D FlagOf(CountryDefinition country)
    {
        if (!_flags.TryGetValue(country.Id, out var flag))
        {
            _flags.Add(country.Id, flag = Flags.Load(country));
        }

        return flag;
    }

    private static void Style(Tree table)
    {
        table.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.22f) });
        table.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        var title = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.35f), BorderColor = new Color("a8976a"), BorderWidthBottom = 1 };
        title.SetContentMarginAll(6);
        foreach (var state in new[] { "title_button_normal", "title_button_hover", "title_button_pressed" })
        {
            table.AddThemeStyleboxOverride(state, title);
        }

        var hovered = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.07f) };
        foreach (var state in new[] { "hovered", "selected", "selected_focus", "hovered_selected", "hovered_selected_focus" })
        {
            table.AddThemeStyleboxOverride(state, hovered);
        }

        table.AddThemeColorOverride("title_button_color", new Color("e6c878"));
        table.AddThemeColorOverride("font_color", new Color("e9e2cc"));
        table.AddThemeColorOverride("font_hovered_color", Colors.White);
        table.AddThemeColorOverride("font_selected_color", Colors.White);
        table.AddThemeColorOverride("guide_color", new Color(1, 1, 1, 0.06f));
        table.AddThemeConstantOverride("v_separation", 5);
        table.AddThemeConstantOverride("draw_guides", 1);
    }
}
