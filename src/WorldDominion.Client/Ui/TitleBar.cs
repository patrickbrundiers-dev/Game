using Godot;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>The golden bar at the top of a panel with a title and, if it belongs to a country, its flag.</summary>
internal sealed partial class TitleBar : PanelContainer
{
    private readonly FlagPicture _flag = new(new Vector2(33, 22)) { Visible = false };
    private readonly Label _title = new()
    {
        ThemeTypeVariation = "TitleLabel",
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
        TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
    };

    /// <summary>Creates the bar and the padded column below it, and puts both into a panel.</summary>
    public static (TitleBar Bar, VBoxContainer Content) AddTo(PanelContainer panel, string title = "")
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 0);
        panel.AddChild(column);
        var bar = new TitleBar();
        bar.Show(title);
        column.AddChild(bar);
        var margin = new MarginContainer();
        foreach (var (side, width) in new[] { ("left", 14), ("right", 14), ("top", 8), ("bottom", 12) })
        {
            margin.AddThemeConstantOverride($"margin_{side}", width);
        }

        column.AddChild(margin);
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 8);
        margin.AddChild(content);

        // A panel grows with its content but never shrinks on its own. Wrapped texts know their height only after a while.
        column.MinimumSizeChanged += () => panel.CallDeferred(Control.MethodName.ResetSize);
        return (bar, content);
    }

    public override void _Ready()
    {
        ThemeTypeVariation = "TitlePanel";
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        AddChild(row);
        row.AddChild(_flag);
        row.AddChild(_title);
    }

    /// <summary>Shows a title, with the flag of a country if one is given.</summary>
    public void Show(string title, CountryDefinition? country = null)
    {
        _title.Text = title;
        _flag.Visible = country is not null;
        if (country is not null)
        {
            _flag.Show(country);
        }
    }
}
