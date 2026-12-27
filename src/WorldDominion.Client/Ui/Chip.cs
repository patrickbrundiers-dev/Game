using Godot;

namespace WorldDominion.Client.Ui;

/// <summary>A symbol with a number and, if it matters, its change per day.</summary>
internal sealed partial class Chip : PanelContainer
{
    private readonly Label _number = new() { ThemeTypeVariation = "NumberLabel" };
    private readonly Label _change = new() { ThemeTypeVariation = "NoteLabel" };

    /// <param name="icon">Name of the picture in the folder Art/ui.</param>
    public Chip(string icon)
    {
        ThemeTypeVariation = "ChipPanel";
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 5);
        AddChild(row);
        var path = $"res://Art/ui/icon_{icon}.png";
        HasIcon = ResourceLoader.Exists(path);
        if (HasIcon)
        {
            row.AddChild(new TextureRect
            {
                Texture = GD.Load<Texture2D>(path),
                CustomMinimumSize = new Vector2(22, 22),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = TextureFilterEnum.LinearWithMipmaps,
                MouseFilter = MouseFilterEnum.Ignore,
            });
        }

        row.AddChild(_number);
        row.AddChild(_change);
    }

    /// <summary>Whether there is a picture. Numbers without one are not shown, because nobody could tell what they are.</summary>
    public bool HasIcon { get; }

    /// <summary>Shows a number and its change per day in thousandths.</summary>
    public void Show(string number, long change)
    {
        _number.Text = number;
        var whole = Math.Round(change / 1000.0);
        _change.Visible = whole != 0;
        _change.Text = (whole > 0 ? "+" : string.Empty) + Texts.Whole(whole);
        _change.AddThemeColorOverride("font_color", whole > 0 ? Sheet.Good : Sheet.Bad);
    }
}
