using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>The world's newspaper. A new issue appears every month, and all old ones can be read again.</summary>
public partial class NewspaperPanel : PanelContainer
{
    private const float PaperWidth = 1080;
    private const float SideWidth = 300;
    private const int Gap = 28;

    /// <summary>Room for the bar at the top, the edges and the row with the buttons.</summary>
    private const float Reserved = 150;

    private static readonly Color Paper = new("e8dfc6");
    private static readonly Color Ink = new("231f18");
    private static readonly Color FadedInk = new("5d5341");

    private static readonly string[] Days = ["Sonntag", "Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag"];

    private readonly List<Button> _older = [];
    private readonly List<Button> _newer = [];
    private Font _headline = null!;
    private Font _body = null!;
    private ScrollContainer _scroll = null!;
    private MarginContainer _page = null!;
    private Label _position = null!;
    private GameSession? _session;
    private int _number;

    public override void _Ready()
    {
        _headline = GD.Load<Font>("res://Art/fonts/PlayfairDisplay-Black.ttf");
        _body = GD.Load<Font>("res://Art/fonts/OldStandard-Regular.ttf");
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 0);
        AddChild(column);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 8);
        var margin = AddMargin(column, 12, 8);
        margin.AddChild(head);
        AddTurn(head, _older, "Ein Jahr zurück", -12);
        AddTurn(head, _older, "Ältere Ausgabe", -1);
        _position = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Center, ThemeTypeVariation = "NoteLabel" };
        head.AddChild(_position);
        AddTurn(head, _newer, "Neuere Ausgabe", 1);
        AddTurn(head, _newer, "Ein Jahr vor", 12);
        Texts.AddButton(head, "Schließen", Hide, "Taste Z");

        var paper = new PanelContainer();
        paper.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = Paper });
        column.AddChild(paper);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        paper.AddChild(_scroll);
        _page = AddMargin(_scroll, 34, 20);
        column.MinimumSizeChanged += () => CallDeferred(Control.MethodName.ResetSize);
    }

    /// <summary>Opens the latest issue.</summary>
    public void Open(GameSession session)
    {
        _session = session;
        Show();
        Turn(CountIssues() - _number);
    }

    private int CountIssues() => Newspaper.CountIssues(GameTime.Start, _session!.CurrentTime);

    private void Turn(int issues)
    {
        var count = CountIssues();
        _number = Math.Clamp(_number + issues, Math.Min(1, count), count);
        _older.ForEach(button => button.Disabled = _number <= 1);
        _newer.ForEach(button => button.Disabled = _number >= count);
        _position.Text = count == 0 ? string.Empty : $"Ausgabe {_number} von {count}";
        foreach (var child in _page.GetChildren())
        {
            _page.RemoveChild(child);
            child.QueueFree();
        }

        var height = GetViewportRect().Size.Y - Reserved;
        _scroll.CustomMinimumSize = new Vector2(PaperWidth, height);
        _scroll.ScrollVertical = 0;
        Print(count == 0 ? null : Newspaper.Create(_session!.News, GameTime.Start, _number, _session!.Player));
    }

    private void Print(NewspaperIssue? issue)
    {
        var page = AddColumn(_page, 8);
        var title = AddLabel(page, "Weltzeitung", _headline, 60, Ink);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.AddThemeConstantOverride("line_spacing", 0);
        AddLine(page, 3);
        if (issue is null)
        {
            AddLabel(page, $"Die erste Ausgabe erscheint am {Day(Newspaper.Create([], GameTime.Start, 1, _session!.Player).Appears)}.", _body, 22, Ink)
                .HorizontalAlignment = HorizontalAlignment.Center;
            return;
        }

        var date = issue.Appears.ToDateTime();
        var line = new HBoxContainer();
        page.AddChild(line);
        AddLabel(line, $"Nr. {issue.Number}", _body, 17, FadedInk).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var middle = AddLabel(line, $"{Days[(int)date.DayOfWeek]}, {Day(issue.Appears)}", _body, 17, FadedInk);
        middle.HorizontalAlignment = HorizontalAlignment.Center;
        var month = issue.Month.ToDateTime();
        var right = AddLabel(line, $"Der {Texts.Months[month.Month - 1]} in der Welt", _body, 17, FadedInk);
        (right.SizeFlagsHorizontal, right.HorizontalAlignment) = (SizeFlags.ExpandFill, HorizontalAlignment.Right);
        AddLine(page, 1);
        if (issue.Lead is not { } lead)
        {
            AddLabel(page, "Ein ruhiger Monat", _headline, 40, Ink);
            AddLabel(page, "Aus aller Welt ist nichts zu melden. Auch das ist eine gute Nachricht.", _body, 21, Ink);
            return;
        }

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", Gap);
        page.AddChild(columns);
        var hasSide = issue.Briefs.Count > 0;
        var main = AddColumn(columns, 14);
        main.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddStory(main, lead, 40, 21);
        if (issue.Stories.Count > 0)
        {
            AddLine(main, 1);
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", Gap);
            grid.AddThemeConstantOverride("v_separation", 18);
            main.AddChild(grid);
            foreach (var story in issue.Stories)
            {
                var cell = AddColumn(grid, 0);
                cell.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                AddStory(cell, story, 23, 17);
            }
        }

        if (!hasSide)
        {
            return;
        }

        columns.AddChild(new ColorRect { Color = FadedInk, CustomMinimumSize = new Vector2(1, 0) });
        var side = AddColumn(columns, 9);
        side.CustomMinimumSize = new Vector2(SideWidth, 0);
        AddLabel(side, "Kurz gemeldet", _headline, 24, Ink);
        foreach (var brief in issue.Briefs)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 9);
            side.AddChild(row);
            AddFlag(row, brief.First, new Vector2(24, 16));
            var headline = NewsTexts.Write(_session!, brief).Headline;
            AddLabel(row, headline.EndsWith('?') ? headline : $"{headline}.", _body, 17, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
    }

    private void AddStory(VBoxContainer column, NewsItem item, int headlineSize, int textSize)
    {
        var (headline, text) = NewsTexts.Write(_session!, item);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        column.AddChild(row);
        AddFlag(row, item.First, headlineSize > 30 ? new Vector2(84, 56) : new Vector2(39, 26));
        var words = AddColumn(row, 6);
        words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddLabel(words, headline, _headline, headlineSize, Ink).AddThemeConstantOverride("line_spacing", -4);
        AddLabel(words, text, _body, textSize, Ink);
    }

    private void AddFlag(HBoxContainer row, CountryId country, Vector2 size)
    {
        var flag = new FlagPicture(size) { SizeFlagsVertical = SizeFlags.ShrinkBegin, Modulate = new Color(0.93f, 0.88f, 0.78f) };
        flag.Show(_session!.GetCountry(country).Definition);

        // Level with the first line of the text.
        var box = AddMargin(row, 0, size.Y < 20 ? 4 : 8);
        box.AddChild(flag);
    }

    private void AddTurn(HBoxContainer row, List<Button> group, string text, int issues) =>
        group.Add(Texts.AddButton(row, text, () => Turn(issues)));

    private static string Day(GameTime time)
    {
        var date = time.ToDateTime();
        return $"{date.Day}. {Texts.Months[date.Month - 1]} {date.Year}";
    }

    private static MarginContainer AddMargin(Container parent, int sides, int ends)
    {
        var margin = new MarginContainer { SizeFlagsHorizontal = parent is HBoxContainer ? SizeFlags.Fill : SizeFlags.ExpandFill };
        foreach (var (side, width) in new[] { ("left", sides), ("right", sides), ("top", ends), ("bottom", ends) })
        {
            margin.AddThemeConstantOverride($"margin_{side}", width);
        }

        parent.AddChild(margin);
        return margin;
    }

    private static VBoxContainer AddColumn(Container parent, int separation)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", separation);
        parent.AddChild(column);
        return column;
    }

    private static Label AddLabel(Container parent, string text, Font font, int size, Color color)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        if (parent is HBoxContainer)
        {
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }

        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
        label.AddThemeConstantOverride("outline_size", 0);
        parent.AddChild(label);
        return label;
    }

    private static void AddLine(VBoxContainer column, float height) =>
        column.AddChild(new ColorRect { Color = Ink, CustomMinimumSize = new Vector2(0, height) });
}
