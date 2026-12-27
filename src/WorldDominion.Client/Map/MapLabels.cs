using Godot;
using WorldDominion.Application;
using WorldDominion.Application.Map;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Map;

/// <summary>
/// Writes country names on the map, the names of the seas, and province names when zoomed in.
/// A name appears only if it fits its area and covers no other name.
/// </summary>
public partial class MapLabels : Control
{
    private const int ProvinceFontSize = 15;
    private const int CapitalFontSize = 16;
    private const int SeaFontSize = 18;

    /// <summary>Names of countries fill this part of their territory if one of the sizes allows it.</summary>
    private const float CountryFill = 0.72f;

    private const float CapitalZoom = 17f;
    private const float CapitalRadius = 4f;

    /// <summary>A few fixed sizes, because every size needs its own pictures of the letters.</summary>
    private static readonly int[] CountryFontSizes = [44, 36, 29, 24, 20, 16, 13];

    /// <summary>Room for the name of a sea in degrees.</summary>
    private const float SeaNameWidth = 11f;

    private static readonly Color SeaNameColor = new("a9c6cf");
    private static readonly Color CountryNameColor = new("f3ecd6");
    private static readonly Color ProvinceNameColor = new("e6dfc8");
    private static readonly Color CapitalColor = new("f4cf62");
    private static readonly Color Outline = new("0c0d0a", 0.8f);
    private static readonly Color SeaOutline = new("0a1c26", 0.5f);

    /// <summary>From this zoom on, provinces are named instead of countries.</summary>
    internal const float ProvinceZoom = 34f;

    // Names may be a little wider than their area. Otherwise most small countries would stay unnamed.
    private const float AllowedOverhang = 1.25f;

    private readonly Dictionary<CountryId, Entry> _countries = [];
    private readonly Dictionary<CountryId, Entry> _capitals = [];
    private List<Entry> _provinces = [];
    private List<Entry> _seas = [];
    private Dictionary<ProvinceId, CountryId> _owners = [];
    private MapCamera? _camera;
    private Font _countryFont = null!;
    private Font _font = null!;

    /// <summary>Where each province has room and where ships gather in each sea zone, in map coordinates.</summary>
    public IReadOnlyDictionary<PlaceId, Vector2> Anchors { get; private set; } = new Dictionary<PlaceId, Vector2>();

    public override void _Ready()
    {
        _countryFont = GD.Load<Font>("res://Map/country_font.tres");
        _font = GD.Load<Font>("res://Art/fonts/BarlowCondensed-SemiBold.ttf");
    }

    /// <summary>Prepares the names of a session.</summary>
    public void ShowSession(GameSession session, MapCamera camera)
    {
        if (_provinces.Count == 0)
        {
            // All sessions have the same provinces.
            var anchors = session.Geometries.ToDictionary(
                geometry => geometry.Province, geometry => LabelPlacer.Place([geometry.Polygons[0]]));
            Anchors = anchors.Select(pair => (Place: (PlaceId)pair.Key, Position: new Vector2((float)pair.Value.X, (float)pair.Value.Y)))
                .Concat(session.Seas.Select(zone => (Place: (PlaceId)zone.Id, Position: MapMeshes.Project(zone.Centre))))
                .ToDictionary(entry => entry.Place, entry => entry.Position);
            _seas = [.. session.Seas.Select(zone => new Entry(zone.Name, SeaAnchor(zone)))];
            _provinces = [.. anchors.Select(pair => new Entry(session.GetProvince(pair.Key).Definition.Name, pair.Value))];
        }

        Refresh(session);
        if (_camera is null)
        {
            _camera = camera;
            camera.ViewChanged += QueueRedraw;
        }

        QueueRedraw();
    }

    /// <summary>Places the names of countries anew whose territory has changed.</summary>
    public void Refresh(GameSession session)
    {
        var owners = session.Geometries.ToDictionary(
            geometry => geometry.Province, geometry => session.GetProvince(geometry.Province).Owner);
        var changed = owners.Where(pair => !_owners.TryGetValue(pair.Key, out var before) || before != pair.Value)
            .SelectMany(pair => _owners.TryGetValue(pair.Key, out var before) ? new[] { before, pair.Value } : [pair.Value])
            .ToHashSet();
        _owners = owners;
        foreach (var country in session.Countries.Where(country => changed.Contains(country.Id)))
        {
            _countries.Remove(country.Id);
            _capitals.Remove(country.Id);
            var owned = session.Geometries.Where(geometry => owners[geometry.Province] == country.Id).ToList();
            if (owned.Count > 0)
            {
                _countries.Add(country.Id, new Entry(country.Name.Replace("ß", "ss", StringComparison.Ordinal).ToUpperInvariant(), Place(country, owned)));
                var (x, y) = MapProjection.Project(country.Capital.Longitude, country.Capital.Latitude);
                _capitals.Add(country.Id, new Entry(country.Capital.Name, new LabelAnchor(x, y, 0)));
            }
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
        if (!detailed)
        {
            DrawCountries(used);
        }

        if (_camera.Zoom.X >= CapitalZoom)
        {
            DrawCapitals(used);
        }

        if (detailed)
        {
            DrawNames(_provinces, ProvinceFontSize, ProvinceNameColor, Outline, 0, used);
        }

        // Ships are shown at the centre of a sea, so its name stands above.
        DrawNames(_seas, SeaFontSize, SeaNameColor, SeaOutline, _camera.Zoom.X >= UnitLayer.FullZoom ? -98 : detailed ? -58 : -32, used);
    }

    private static LabelAnchor SeaAnchor(SeaZoneDefinition zone)
    {
        var center = MapMeshes.Project(zone.Centre);
        return new LabelAnchor(center.X, center.Y, SeaNameWidth);
    }

    private void DrawCountries(List<Rect2> used)
    {
        foreach (var (name, anchor) in _countries.Values.OrderByDescending(entry => entry.Anchor.Width))
        {
            var room = anchor.Width * _camera!.Zoom.X;
            foreach (var size in CountryFontSizes)
            {
                // The smallest size may be a little wider than the territory.
                var width = _countryFont.GetStringSize(name, HorizontalAlignment.Left, -1, size).X;
                if (width <= room * (size == CountryFontSizes[^1] ? AllowedOverhang : CountryFill))
                {
                    TryDraw(_countryFont, name, ToScreen(anchor), width, size, CountryNameColor, Outline, used);
                    break;
                }
            }
        }
    }

    /// <summary>A capital is a golden dot. Its name stands beside it if there is room.</summary>
    private void DrawCapitals(List<Rect2> used)
    {
        var screen = GetViewportRect();
        foreach (var (name, anchor) in _capitals.Values)
        {
            var position = ToScreen(anchor);
            var dot = new Rect2(position, Vector2.Zero).Grow(CapitalRadius + 1);
            if (!screen.HasPoint(position) || used.Any(other => other.Intersects(dot)))
            {
                continue;
            }

            used.Add(dot);
            DrawCircle(position, CapitalRadius + 1.5f, new Color("0c0d0a"), antialiased: true);
            DrawCircle(position, CapitalRadius, CapitalColor, antialiased: true);
            var width = _font.GetStringSize(name, HorizontalAlignment.Left, -1, CapitalFontSize).X;
            TryDraw(_font, name, position + new Vector2((width / 2) + 9, -8), width, CapitalFontSize, CountryNameColor, Outline, used);
        }
    }

    private Vector2 ToScreen(LabelAnchor anchor) =>
        ((new Vector2((float)anchor.X, (float)anchor.Y) - _camera!.VisibleArea.Position) * _camera.Zoom).Round();

    /// <summary>Writes a name if it is on the screen and covers no other.</summary>
    private void TryDraw(Font font, string name, Vector2 center, float width, int size, Color color, Color outline, List<Rect2> used)
    {
        var box = new Rect2(center.X - (width / 2), center.Y - (size / 2f), width, size).Grow(3);
        if (!GetViewportRect().Intersects(box) || used.Any(other => other.Intersects(box)))
        {
            return;
        }

        used.Add(box);
        var baseline = new Vector2(box.Position.X + 3, center.Y + (size * 0.36f));
        DrawStringOutline(font, baseline, name, HorizontalAlignment.Left, -1, size, 5, outline);
        DrawString(font, baseline, name, HorizontalAlignment.Left, -1, size, color);
    }

    private void DrawNames(IEnumerable<Entry> entries, int fontSize, Color color, Color outline, float offset, List<Rect2> used)
    {
        foreach (var (name, anchor) in entries.OrderByDescending(entry => entry.Anchor.Width))
        {
            var width = _font.GetStringSize(name, HorizontalAlignment.Left, -1, fontSize).X;
            if (width <= anchor.Width * _camera!.Zoom.X * AllowedOverhang)
            {
                TryDraw(_font, name, ToScreen(anchor) + new Vector2(0, offset), width, fontSize, color, outline, used);
            }
        }
    }

    private static LabelAnchor Place(CountryDefinition country, List<ProvinceGeometry> owned)
    {
        var home = owned.Find(geometry => geometry.Province == country.CapitalProvince) ?? owned[0];
        return LabelPlacer.Place(LabelPlacer.FindMainland(
            home.Polygons[0], owned.SelectMany(geometry => geometry.Polygons)));
    }

    private sealed record Entry(string Name, LabelAnchor Anchor);
}
