using Godot;

namespace WorldDominion.Client.Ui;

/// <summary>How a line of a <see cref="Sheet"/> looks.</summary>
internal enum LineKind
{
    /// <summary>A golden heading.</summary>
    Section,

    /// <summary>A name on the left and a value on the right.</summary>
    Row,

    /// <summary>Running text.</summary>
    Text,

    /// <summary>A bar with a name in front and a number behind.</summary>
    Meter,
}

/// <summary>One line of a <see cref="Sheet"/>.</summary>
/// <param name="Kind">How it looks.</param>
/// <param name="Text">The name or the text.</param>
/// <param name="Value">What stands on the right.</param>
/// <param name="Color">Colour of the value, of the text or of the bar, if it is not the usual one.</param>
/// <param name="Percent">How full the bar is.</param>
internal readonly record struct SheetLine(LineKind Kind, string Text, string Value = "", Color? Color = null, int Percent = 0);

/// <summary>
/// A list of facts. The controls are reused as long as the kinds of lines stay the same, because the facts are shown anew
/// with every hour of the game.
/// </summary>
internal sealed partial class Sheet : VBoxContainer
{
    public static readonly Color Bad = new("ef8468");
    public static readonly Color Warning = new("e6b45c");
    public static readonly Color Good = new("8fcf74");
    public static readonly Color Muted = new("b9b196");

    private const int RowGap = 12;
    private const int MeterNameWidth = 88;

    private readonly List<LineKind> _kinds = [];
    private readonly List<(Label Text, Label? Value, ProgressBar? Bar)> _lines = [];
    private readonly float _width;

    /// <param name="width">Width in pixels. Long texts are wrapped.</param>
    public Sheet(float width)
    {
        _width = width;
        AddThemeConstantOverride("separation", 2);
        CustomMinimumSize = new Vector2(width, 0);
    }

    /// <summary>Shows these lines instead of the ones before.</summary>
    public void Show(IReadOnlyList<SheetLine> lines)
    {
        if (!lines.Select(line => line.Kind).SequenceEqual(_kinds))
        {
            Build(lines);
        }

        for (var i = 0; i < lines.Count; i++)
        {
            var (text, value, bar) = _lines[i];
            var line = lines[i];
            text.Text = line.Text;
            if (value is not null)
            {
                value.Text = line.Value;
                if (line.Kind == LineKind.Row)
                {
                    // Without this, a wrapped text asks for a height as if it had no width at all.
                    value.CustomMinimumSize = new Vector2(_width - RowGap - text.GetCombinedMinimumSize().X, 0);
                }
            }

            if (bar is not null)
            {
                bar.Value = line.Percent;
                ((StyleBoxFlat)bar.GetThemeStylebox("fill")).BgColor = line.Color ?? Warning;
            }
            else if ((value ?? text) is var colored && line.Color is { } color)
            {
                colored.AddThemeColorOverride("font_color", color);
            }
            else
            {
                (value ?? text).RemoveThemeColorOverride("font_color");
            }
        }

        AlignMeters();
    }

    /// <summary>Bars that stand next to each other begin at the same place, so that they can be compared.</summary>
    private void AlignMeters()
    {
        for (var from = 0; from < _kinds.Count; from++)
        {
            var count = _kinds.Skip(from).TakeWhile(kind => kind == LineKind.Meter).Count();
            var names = _lines.GetRange(from, count).ConvertAll(line => line.Text);
            names.ForEach(name => name.CustomMinimumSize = new Vector2(MeterNameWidth, 0));
            var width = names.Count == 0 ? 0 : names.Max(name => name.GetCombinedMinimumSize().X);
            names.ForEach(name => name.CustomMinimumSize = new Vector2(width, 0));
            from += count;
        }
    }

    private void Build(IReadOnlyList<SheetLine> lines)
    {
        _kinds.Clear();
        _kinds.AddRange(lines.Select(line => line.Kind));
        _lines.Clear();
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        foreach (var kind in _kinds)
        {
            _lines.Add(kind switch
            {
                LineKind.Section => (AddSection(this, string.Empty), null, null),
                LineKind.Row => AddRow(),
                LineKind.Meter => AddMeter(),
                _ => (AddText(), null, null),
            });
        }
    }

    /// <summary>Adds a golden heading with a thin line below.</summary>
    public static Label AddSection(Container parent, string text)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 1);
        parent.AddChild(box);
        if (box.GetIndex() > 0)
        {
            box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 5) });
        }

        var label = new Label { Text = text, ThemeTypeVariation = "SectionLabel" };
        box.AddChild(label);
        box.AddChild(new ColorRect { Color = new Color(1, 1, 1, 0.13f), CustomMinimumSize = new Vector2(0, 1) });
        return label;
    }

    private Label AddText()
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(_width, 0) };
        AddChild(label);
        return label;
    }

    private (Label Text, Label? Value, ProgressBar? Bar) AddRow()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", RowGap);
        AddChild(row);
        var text = new Label { SizeFlagsVertical = SizeFlags.ShrinkBegin };
        row.AddChild(text);
        var value = new Label
        {
            ThemeTypeVariation = "ValueLabel",
            HorizontalAlignment = HorizontalAlignment.Right,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        row.AddChild(value);
        return (text, value, null);
    }

    private (Label Text, Label? Value, ProgressBar? Bar) AddMeter()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        AddChild(row);
        var text = new Label { CustomMinimumSize = new Vector2(MeterNameWidth, 0), ThemeTypeVariation = "NoteLabel" };
        row.AddChild(text);
        var bar = new ProgressBar
        {
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 11),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat
        {
            BorderColor = new Color(1, 1, 1, 0.25f),
            BorderWidthTop = 2,
        });
        row.AddChild(bar);
        var value = new Label
        {
            ThemeTypeVariation = "ValueLabel",
            CustomMinimumSize = new Vector2(32, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        row.AddChild(value);
        return (text, value, bar);
    }
}
