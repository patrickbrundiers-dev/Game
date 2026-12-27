using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Map;

/// <summary>
/// Shows all divisions as counters. Divisions that stand together or march together share one counter.
/// Between two provinces the position is estimated from the hours left; the simulation knows only provinces.
/// </summary>
public partial class UnitLayer : Control
{
    private const float SmallestZoom = 9f;
    private const float FullZoom = 42f;

    private readonly List<Stack> _stacks = [];
    private GameSession? _session;
    private MapCamera? _camera;
    private IReadOnlyDictionary<ProvinceId, Vector2> _anchors = new Dictionary<ProvinceId, Vector2>();
    private Dictionary<CountryId, Color> _colors = [];
    private HashSet<DivisionId> _selected = [];

    /// <summary>Shows the divisions of a session.</summary>
    public void ShowSession(GameSession session, MapCamera camera, IReadOnlyDictionary<ProvinceId, Vector2> anchors)
    {
        _session = session;
        _anchors = anchors;
        _colors = session.Countries.ToDictionary(
            country => country.Id, country => new Color((uint)((country.ColorRgb << 8) | 0xFF)));
        if (_camera is null)
        {
            _camera = camera;
            camera.ViewChanged += QueueRedraw;
        }

        Refresh([]);
    }

    /// <summary>Takes over the current positions and the selection.</summary>
    public void Refresh(IEnumerable<DivisionId> selected)
    {
        _selected = [.. selected];
        _stacks.Clear();
        _stacks.AddRange(_session!.Divisions
            .GroupBy(division => (
                division.Owner,
                division.Location,
                Next: division.Path.Count > 0 ? division.Path[0] : (ProvinceId?)null,
                division.StageHours,
                division.StageHoursLeft))
            .Select(group => new Stack([.. group.OrderByDescending(division => _selected.Contains(division.Id))]))
            .OrderBy(stack => stack.Divisions.Any(division => _selected.Contains(division.Id))));
        QueueRedraw();
    }

    /// <summary>The divisions of the counter at a point on the screen, or an empty list.</summary>
    public IReadOnlyList<DivisionInfo> FindAt(Vector2 position)
    {
        if (!AreCountersVisible)
        {
            return [];
        }

        var size = IsFull ? UnitCounter.FullSize : UnitCounter.SmallSize;
        var hit = _stacks.FindLast(stack => new Rect2(ScreenPosition(stack) - (size / 2), size).HasPoint(position));
        return hit?.Divisions ?? [];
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
        if (_session is null || !AreCountersVisible)
        {
            return;
        }

        foreach (var division in _stacks.SelectMany(stack => stack.Divisions)
            .Where(division => division.Path.Count > 0 && _selected.Contains(division.Id)))
        {
            DrawPath(division);
        }

        var screen = GetViewportRect().Grow(UnitCounter.FullSize.X);
        foreach (var stack in _stacks)
        {
            var position = ScreenPosition(stack);
            if (screen.HasPoint(position))
            {
                UnitCounter.Draw(
                    this,
                    position,
                    stack.Divisions,
                    _colors[stack.Divisions[0].Owner],
                    _selected.Contains(stack.Divisions[0].Id),
                    IsFull);
            }
        }
    }

    private bool AreCountersVisible => _camera is not null && _camera.Zoom.X >= SmallestZoom;

    private bool IsFull => _camera!.Zoom.X >= FullZoom;

    private void DrawPath(DivisionInfo division)
    {
        Vector2[] points = [MapPosition(division), .. division.Path.Select(province => _anchors[province])];
        Vector2[] line = [.. points.Select(ToScreen)];
        DrawPolyline(line, new Color(0, 0, 0, 0.5f), 6, true);
        DrawPolyline(line, new Color("ffd24a"), 3, true);
        var direction = (line[^1] - line[^2]).Normalized() * 12;
        var side = direction.Orthogonal() * 0.6f;
        if (direction != Vector2.Zero)
        {
            DrawColoredPolygon([line[^1] + direction, line[^1] + side, line[^1] - side], new Color("ffd24a"));
        }
    }

    private Vector2 ScreenPosition(Stack stack)
    {
        // Counters stand above the name of the province.
        var offset = IsFull ? new Vector2(0, -(UnitCounter.FullSize.Y / 2) - 12) : Vector2.Zero;
        return (ToScreen(MapPosition(stack.Divisions[0])) + offset).Round();
    }

    private Vector2 MapPosition(DivisionInfo division)
    {
        var from = _anchors[division.Location];
        return division.Path.Count == 0
            ? from
            : from.Lerp(_anchors[division.Path[0]], 1 - (division.StageHoursLeft / (float)division.StageHours));
    }

    private Vector2 ToScreen(Vector2 mapPosition) => (mapPosition - _camera!.VisibleArea.Position) * _camera.Zoom;

    private sealed record Stack(IReadOnlyList<DivisionInfo> Divisions);
}
