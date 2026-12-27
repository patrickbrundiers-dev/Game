using Godot;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Map;

/// <summary>Draws unit counters: a bevelled frame with a size mark, a symbol and a name. All shapes are drawn by this code.</summary>
internal static class UnitCounter
{
    /// <summary>Size of a counter with its name.</summary>
    public static readonly Vector2 FullSize = new(74, 50);

    /// <summary>Size of a counter without a name, used when the map is zoomed out.</summary>
    public static readonly Vector2 SmallSize = new(34, 26);

    private const float Bevel = 5f;

    private static readonly Color Frame = new("b9bdb8");
    private static readonly Color SelectedFrame = new("ffd24a");
    private static readonly Color Ink = new("e6e4da");
    private static readonly Color Shade = new("1a1f1e");
    private static readonly Color SeaColor = new("2f6494");

    /// <summary>Draws one counter centred on a point.</summary>
    /// <param name="canvas">Where to draw.</param>
    /// <param name="center">Centre on the screen.</param>
    /// <param name="divisions">The divisions it stands for. The first one gives symbol and name.</param>
    /// <param name="country">Colour of the country.</param>
    /// <param name="selected">Whether to highlight it.</param>
    /// <param name="full">Whether there is room for the name.</param>
    public static void Draw(
        CanvasItem canvas, Vector2 center, IReadOnlyList<DivisionInfo> divisions, Color country, bool selected, bool full)
    {
        var size = full ? FullSize : SmallSize;
        var box = new Rect2(center - (size / 2), size);
        canvas.DrawColoredPolygon(Outline(new Rect2(box.Position + new Vector2(2, 3), box.Size)), new Color(0, 0, 0, 0.35f));
        // Everything at sea is blue, and a stripe shows the country.
        var isAtSea = divisions[0].Location.IsSea;
        var top = isAtSea ? SeaColor : country.Darkened(0.3f);
        canvas.DrawColoredPolygon(Outline(box), isAtSea ? SeaColor.Darkened(0.35f) : country.Darkened(0.45f));
        canvas.DrawColoredPolygon(
            Outline(new Rect2(box.Position, new Vector2(box.Size.X, box.Size.Y * 0.45f))), top);
        if (isAtSea)
        {
            canvas.DrawRect(new Rect2(box.Position.X + 1, box.Position.Y + Bevel, full ? 7 : 4, box.Size.Y - (2 * Bevel)), country);
        }

        var symbol = full
            ? new Rect2(box.Position + new Vector2(17, 9), new Vector2(40, 22))
            : box.Grow(-5);
        DrawSymbol(canvas, symbol, divisions[0].Type.Symbol);
        if (isAtSea && full && !divisions[0].Type.IsNaval)
        {
            DrawHull(canvas, new Vector2(center.X, box.Position.Y + 31));
        }

        var frame = Outline(box);
        canvas.DrawPolyline([.. frame, frame[0]], Shade, selected ? 5f : 4f, true);
        canvas.DrawPolyline([.. frame, frame[0]], selected ? SelectedFrame : Frame, 2f, true);

        var font = ThemeDB.FallbackFont;
        if (full)
        {
            DrawSizeMark(canvas, new Vector2(center.X, box.Position.Y));
            var stripe = new Rect2(box.Position.X + 3, box.End.Y - 16, box.Size.X - 6, 13);
            canvas.DrawRect(stripe, new Color(0, 0, 0, 0.45f));
            canvas.DrawString(
                font, stripe.Position + new Vector2(0, 10), divisions[0].ShortName, HorizontalAlignment.Center, stripe.Size.X, 10, Ink);
        }

        // Average organisation in green and strength in orange.
        DrawBar(canvas, new Rect2(box.Position.X + 3, box.End.Y + 2, box.Size.X - 6, 3), divisions.Average(division => division.Organisation), new Color("63b04f"));
        DrawBar(canvas, new Rect2(box.Position.X + 3, box.End.Y + 6, box.Size.X - 6, 3), divisions.Average(division => division.Strength), new Color("d58a2a"));

        if (divisions.Count > 1)
        {
            var badge = new Vector2(box.End.X - 1, box.Position.Y + 1);
            canvas.DrawCircle(badge, 9, Shade);
            canvas.DrawCircle(badge, 8, selected ? SelectedFrame : Frame);
            canvas.DrawString(
                font, badge + new Vector2(-9, 4), $"{divisions.Count}", HorizontalAlignment.Center, 18, 11, Shade);
        }
    }

    /// <summary>Troops on transports stand on a hull.</summary>
    private static void DrawHull(CanvasItem canvas, Vector2 center) => canvas.DrawColoredPolygon(
        [center + new Vector2(-25, -3), center + new Vector2(27, -3), center + new Vector2(20, 3), center + new Vector2(-20, 3)], Ink);

    private static void DrawBar(CanvasItem canvas, Rect2 box, double value, Color color)
    {
        canvas.DrawRect(box.Grow(1), Shade);
        canvas.DrawRect(new Rect2(box.Position, new Vector2(box.Size.X * (float)(value / DivisionCondition.Full), box.Size.Y)), color);
    }

    /// <summary>Two crosses stand for a division.</summary>
    private static void DrawSizeMark(CanvasItem canvas, Vector2 top)
    {
        var box = new Rect2(top - new Vector2(13, 6), new Vector2(26, 12));
        canvas.DrawRect(box, Shade);
        canvas.DrawRect(box, Frame, false, 1.5f);
        foreach (var x in new[] { -5f, 5f })
        {
            canvas.DrawLine(top + new Vector2(x - 3, -3), top + new Vector2(x + 3, 3), Ink, 1.5f, true);
            canvas.DrawLine(top + new Vector2(x - 3, 3), top + new Vector2(x + 3, -3), Ink, 1.5f, true);
        }
    }

    private static void DrawSymbol(CanvasItem canvas, Rect2 box, UnitSymbol symbol)
    {
        // Shapes are described on a field of 40 x 22 and fitted into the box.
        var scale = Mathf.Min(box.Size.X / 40, box.Size.Y / 22);
        var origin = box.GetCenter() - (new Vector2(20, 11) * scale);
        Vector2 At(float x, float y) => origin + (new Vector2(x, y) * scale);
        void Fill(params Vector2[] points) => canvas.DrawColoredPolygon([.. points.Select(p => At(p.X, p.Y))], Ink);
        void Line(float x1, float y1, float x2, float y2, float width) =>
            canvas.DrawLine(At(x1, y1), At(x2, y2), Ink, width * scale, true);

        switch (symbol)
        {
            case UnitSymbol.Infantry:
                // Two crossed rifles: thin barrels, broad stocks.
                Line(7, 2, 27, 15, 1.8f);
                Line(25, 13.5f, 34, 20, 4);
                Line(33, 2, 13, 15, 1.8f);
                Line(15, 13.5f, 6, 20, 4);
                break;
            case UnitSymbol.Mountain:
                Fill(new(2, 21), new(14, 3), new(26, 21));
                Fill(new(20, 21), new(28, 8), new(38, 21));
                canvas.DrawPolyline([At(14, 3), At(12.5f, 9), At(16, 13), At(15, 20)], Shade, 1.4f * scale, true);
                break;
            case UnitSymbol.Cavalry:
                // A horseshoe.
                canvas.DrawArc(At(20, 10), 8 * scale, Mathf.DegToRad(130), Mathf.DegToRad(410), 24, Ink, 4 * scale, true);
                Line(14.8f, 16, 12.5f, 20.5f, 4);
                Line(25.2f, 16, 27.5f, 20.5f, 4);
                break;
            case UnitSymbol.Armor:
                Fill(new(3, 11), new(8, 9), new(33, 9), new(37, 12), new(35, 14), new(4, 14));
                Fill(new(12, 9), new(14, 3), new(24, 3), new(27, 9));
                Line(25, 5.5f, 39, 5.5f, 1.8f);
                Fill(new(3, 15), new(36, 15), new(33, 21), new(7, 21));
                foreach (var x in new[] { 10f, 16.5f, 23f, 29.5f })
                {
                    canvas.DrawCircle(At(x, 18), 2 * scale, Shade);
                }

                break;
            case UnitSymbol.Ship:
                // A warship from the side: hull, superstructure, funnel, mast and two guns.
                Fill(new(1, 13), new(39, 12), new(35, 19), new(5, 19));
                Fill(new(14, 13), new(15, 8), new(26, 8), new(27, 13));
                Fill(new(20, 8), new(20.5f, 4), new(23.5f, 4), new(24, 8));
                Line(17.5f, 8, 17.5f, 1.5f, 1.4f);
                Line(8, 11.5f, 2.5f, 8.5f, 1.6f);
                Fill(new(7, 13), new(8, 10), new(12, 10), new(13, 13));
                Line(32, 11, 38, 8, 1.6f);
                Fill(new(28, 13), new(29, 10), new(32, 10), new(33, 13));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(symbol), symbol, "Unknown symbol.");
        }
    }

    private static Vector2[] Outline(Rect2 box)
    {
        var (left, top, right, bottom) = (box.Position.X, box.Position.Y, box.End.X, box.End.Y);
        return
        [
            new(left + Bevel, top), new(right - Bevel, top), new(right, top + Bevel), new(right, bottom - Bevel),
            new(right - Bevel, bottom), new(left + Bevel, bottom), new(left, bottom - Bevel), new(left, top + Bevel),
        ];
    }
}
