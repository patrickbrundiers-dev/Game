using Godot;
using WorldDominion.Application;
using WorldDominion.Application.Map;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Map;

/// <summary>
/// Writes country names on the map, and province names when zoomed in.
/// A name appears only if it fits its area and covers no other name.
/// </summary>
public partial class MapLabels : Control
{
    private const int CountryFontSize = 18;
    private const int ProvinceFontSize = 13;
    private const float ProvinceZoom = 34f;

    // Names may be a little wider than their area. Otherwise most small countries would stay unnamed.
    private const float AllowedOverhang = 1.25f;

    private List<Entry> _countries = [];
    private List<Entry> _provinces = [];
    private MapCamera? _camera;

    /// <summary>Where each province has room, in map coordinates.</summary>
    public IReadOnlyDictionary<ProvinceId, Vector2> Anchors { get; private set; } = new Dictionary<ProvinceId, Vector2>();

    /// <summary>Prepares the names of a session.</summary>
    public void ShowSession(GameSession session, MapCamera camera)
    {
        var anchors = session.Geometries.ToDictionary(
            geometry => geometry.Province, geometry => LabelPlacer.Place([geometry.Polygons[0]]));
        Anchors = anchors.ToDictionary(pair => pair.Key, pair => new Vector2((float)pair.Value.X, (float)pair.Value.Y));
        _provinces = [.. anchors.Select(pair => new Entry(session.GetProvince(pair.Key).Definition.Name, pair.Value))];
        _countries = [.. session.Countries.Select(country => new Entry(country.Name, Place(session, country)))];
        if (_camera is null)
        {
            _camera = camera;
            camera.ViewChanged += QueueRedraw;
        }

        QueueRedraw();
    }

    public override void _ExitTree()
    {
        if (_camera is not null)
        {
            _camera.ViewChanged -= QueueRedraw;
        }
    }

    public override void _Draw()
    {
        if (_camera is null)
        {
            return;
        }

        var used = new List<Rect2>();
        var detailed = _camera.Zoom.X >= ProvinceZoom;
        DrawNames(detailed ? _provinces : _countries, detailed ? ProvinceFontSize : CountryFontSize, used);
    }

    private void DrawNames(List<Entry> entries, int fontSize, List<Rect2> used)
    {
        var font = GetThemeDefaultFont();
        var visible = _camera!.VisibleArea;
        var screen = GetViewportRect();
        foreach (var (name, anchor) in entries.OrderByDescending(entry => entry.Anchor.Width))
        {
            var width = font.GetStringSize(name, HorizontalAlignment.Left, -1, fontSize).X;
            if (width > anchor.Width * _camera.Zoom.X * AllowedOverhang)
            {
                continue;
            }

            var center = ((new Vector2((float)anchor.X, (float)anchor.Y) - visible.Position) * _camera.Zoom).Round();
            var box = new Rect2(center.X - (width / 2), center.Y - (fontSize / 2f), width, fontSize).Grow(3);
            if (!screen.Intersects(box) || used.Any(other => other.Intersects(box)))
            {
                continue;
            }

            used.Add(box);
            var baseline = new Vector2(box.Position.X + 3, center.Y + (fontSize * 0.36f));
            DrawStringOutline(font, baseline, name, HorizontalAlignment.Left, -1, fontSize, 5, new Color(0, 0, 0, 0.7f));
            DrawString(font, baseline, name, HorizontalAlignment.Left, -1, fontSize, Colors.White);
        }
    }

    private static LabelAnchor Place(GameSession session, CountryDefinition country)
    {
        var owned = session.Geometries.Where(geometry => session.GetProvince(geometry.Province).Owner == country.Id).ToList();
        var capital = session.FindProvince(new GeoPoint(
            (int)(country.Capital.Longitude * GeoPoint.UnitsPerDegree),
            (int)(country.Capital.Latitude * GeoPoint.UnitsPerDegree)));
        var home = owned.Find(geometry => geometry.Province == capital) ?? owned[0];
        return LabelPlacer.Place(LabelPlacer.FindMainland(
            home.Polygons[0], owned.SelectMany(geometry => geometry.Polygons)));
    }

    private sealed record Entry(string Name, LabelAnchor Anchor);
}
