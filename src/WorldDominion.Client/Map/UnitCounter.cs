using Godot;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Map;

/// <summary>What the frame of a counter tells.</summary>
internal enum CounterFrame
{
    /// <summary>Own, allied or neutral troops.</summary>
    Own,

    /// <summary>Troops of a country at war with the player.</summary>
    Foe,

    /// <summary>Selected troops.</summary>
    Selected,
}

/// <summary>
/// Draws unit counters: a metal frame with a size mark, a symbol, flag and name. The field is green on land, blue at sea and red for aircraft.
/// The pictures are made by build/art/bake_ui.js.
/// </summary>
internal sealed class UnitCounter
{
    /// <summary>Size of a counter with its name.</summary>
    public static readonly Vector2 FullSize = new(84, 57);

    /// <summary>Size of a counter without a name, used when the map is zoomed out.</summary>
    public static readonly Vector2 SmallSize = new(40, 28);

    /// <summary>The pictures of the frames have room for shadow and glow on each side.</summary>
    private static readonly Vector2 Margin = new(10, 10);

    private static readonly Color Ink = new("f4f0e2");
    private static readonly Color Shade = new("0c0f10");
    private static readonly Color OrganisationColor = new("7cc25c");
    private static readonly Color StrengthColor = new("e89a35");

    private readonly Dictionary<(string Field, CounterFrame Frame, bool Full), Texture2D> _frames = [];
    private readonly Dictionary<UnitSymbol, Texture2D> _symbols = LoadSymbols(string.Empty);
    private readonly Dictionary<UnitSymbol, Texture2D> _smallSymbols = LoadSymbols("_small");
    private readonly Texture2D _division = GD.Load<Texture2D>("res://Art/units/mark_division.png");
    private readonly Texture2D _squadron = GD.Load<Texture2D>("res://Art/units/mark_squadron.png");
    private readonly Texture2D _wing = GD.Load<Texture2D>("res://Art/units/mark_wing.png");
    private readonly Texture2D _count = GD.Load<Texture2D>("res://Art/units/count.png");
    private readonly Font _font = GD.Load<Font>("res://Art/fonts/BarlowCondensed-SemiBold.ttf");

    public UnitCounter()
    {
        foreach (var (frame, name) in new[] { (CounterFrame.Own, "own"), (CounterFrame.Foe, "foe"), (CounterFrame.Selected, "selected") })
        {
            foreach (var field in new[] { "land", "sea", "air" })
            {
                var path = $"res://Art/units/{field}_{name}";
                _frames.Add((field, frame, true), GD.Load<Texture2D>($"{path}.png"));
                _frames.Add((field, frame, false), GD.Load<Texture2D>($"{path}_small.png"));
            }
        }
    }

    /// <summary>Draws one counter centred on a point.</summary>
    /// <param name="canvas">Where to draw.</param>
    /// <param name="center">Centre on the screen.</param>
    /// <param name="divisions">The divisions it stands for. The first one gives symbol and name.</param>
    /// <param name="flag">Flag of the country.</param>
    /// <param name="frame">Which frame it gets.</param>
    /// <param name="full">Whether there is room for the name.</param>
    public void Draw(
        CanvasItem canvas, Vector2 center, IReadOnlyList<DivisionInfo> divisions, Texture2D flag, CounterFrame frame, bool full)
    {
        var size = full ? FullSize : SmallSize;
        var box = new Rect2(center - (size / 2), size);
        var type = divisions[0].Type;
        var field = type.IsAir ? "air" : divisions[0].Location.IsSea ? "sea" : "land";
        canvas.DrawTextureRect(_frames[(field, frame, full)], new Rect2(box.Position - Margin, box.Size + (2 * Margin)), false);

        var symbol = (full ? _symbols : _smallSymbols)[type.Symbol];
        var height = size.Y * (type.IsNaval ? 0.92f : type.IsAir ? 0.84f : full ? 0.76f : 0.84f);
        var picture = new Vector2(height * symbol.GetWidth() / symbol.GetHeight(), height);
        var top = full ? box.Position.Y + (type.IsNaval ? -5 : type.IsAir ? -7 : 2) : center.Y - (height / 2) - 1;
        canvas.DrawTextureRect(symbol, new Rect2(center.X - (picture.X / 2), top, picture), false);

        if (full)
        {
            var mark = type.IsAir ? _wing : type.IsNaval ? _squadron : _division;
            canvas.DrawTextureRect(mark, new Rect2(center.X - 13, box.Position.Y - 6, 26, 14), false);
            DrawName(canvas, new Vector2(center.X, box.End.Y - 6), divisions[0].ShortName, flag);
        }
        else
        {
            DrawFlag(canvas, flag, new Rect2(box.Position.X + 3, box.End.Y - 11, 12, 8));
        }

        // Average organisation in green and strength in orange.
        var bar = new Rect2(box.Position.X + 5, box.End.Y + 1, box.Size.X - 10, full ? 4 : 3);
        DrawBar(canvas, bar, divisions.Average(division => division.Organisation), OrganisationColor);
        DrawBar(canvas, bar with { Position = bar.Position + new Vector2(0, bar.Size.Y + 1) }, divisions.Average(division => division.Strength), StrengthColor);

        if (divisions.Count > 1)
        {
            var radius = divisions.Count > 99 ? 12 : 10;
            var badge = new Vector2(box.End.X - 1, box.Position.Y + 1);
            canvas.DrawTextureRect(_count, new Rect2(badge - new Vector2(radius, radius), new Vector2(radius, radius) * 2), false);
            canvas.DrawString(
                _font, badge + new Vector2(-radius, 5), $"{divisions.Count}", HorizontalAlignment.Center, radius * 2, 14, new Color("16191a"));
        }
    }

    private static Dictionary<UnitSymbol, Texture2D> LoadSymbols(string suffix) => Enum.GetValues<UnitSymbol>()
        .ToDictionary(symbol => symbol, symbol => GD.Load<Texture2D>($"res://Art/units/symbol_{symbol}{suffix}.png"));

    private void DrawName(CanvasItem canvas, Vector2 baseline, string name, Texture2D flag)
    {
        const int Size = 13;
        const float FlagWidth = 14;
        var room = FullSize.X - FlagWidth - 13;
        var width = Mathf.Min(room, _font.GetStringSize(name, HorizontalAlignment.Left, -1, Size).X);
        var left = baseline.X - ((width + FlagWidth + 4) / 2);
        DrawFlag(canvas, flag, new Rect2(left, baseline.Y - 9, FlagWidth, 9));
        canvas.DrawString(
            _font, new Vector2(left + FlagWidth + 4, baseline.Y), name, HorizontalAlignment.Left, room, Size, Ink);
    }

    private static void DrawFlag(CanvasItem canvas, Texture2D flag, Rect2 box)
    {
        canvas.DrawRect(box.Grow(1), new Color("d9d4c0"));
        canvas.DrawTextureRect(flag, box, false);
    }

    private static void DrawBar(CanvasItem canvas, Rect2 box, double value, Color color)
    {
        canvas.DrawRect(box, Shade);
        var filled = new Rect2(box.Position + Vector2.One, new Vector2((box.Size.X - 2) * (float)(value / DivisionCondition.Full), box.Size.Y - 1));
        canvas.DrawRect(filled, color);
    }
}
