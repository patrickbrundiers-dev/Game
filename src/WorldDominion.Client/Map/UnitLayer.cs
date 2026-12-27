using Godot;
using WorldDominion.Application;
using WorldDominion.Application.Map;
using WorldDominion.Client.Ui;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Map;

/// <summary>
/// Shows all divisions as counters. Divisions that stand together or march together share one counter, and so do
/// divisions of a country on land whose counters would cover each other.
/// Between two places the position is estimated from the hours left; the simulation knows only provinces and sea zones.
/// </summary>
public partial class UnitLayer : Control
{
    private const float SmallestZoom = 9f;

    /// <summary>In kilometres. A longer range reaches around the pole and makes no closed line on the map.</summary>
    private const int MostShownRange = 3000;

    /// <summary>From this zoom on, counters show names.</summary>
    internal const float FullZoom = 78f;

    private static readonly Color AttackColor = new("d23a22", 0.92f);
    private static readonly Color AttackOutline = new("2a0a05", 0.85f);
    private static readonly Color PathColor = new("ffe08a");
    private static readonly Color OwnRaid = new("8fd3f0");
    private static readonly Color HostileRaid = new("ff7a5c");
    private static readonly Color OtherRaid = new("d8d2c0");

    private readonly List<Stack> _stacks = [];
    private readonly List<Stack> _counters = [];
    private readonly List<BattleInfo> _battles = [];
    private IReadOnlyList<AirRaidInfo> _raids = [];
    private GameSession? _session;
    private MapCamera? _camera;
    private IReadOnlyDictionary<PlaceId, Vector2> _anchors = new Dictionary<PlaceId, Vector2>();
    private Dictionary<CountryId, Texture2D> _flags = [];
    private HashSet<CountryId> _enemies = [];
    private float _arrangedZoom;
    private UnitCounter _art = null!;
    private Font _font = null!;
    private Texture2D[] _badges = [];
    private HashSet<DivisionId> _selected = [];

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _art = new UnitCounter();
        _font = GD.Load<Font>("res://Ui/title_font.tres");
        _badges = [Badge("good"), Badge("bad"), Badge("other")];

        static Texture2D Badge(string name) => GD.Load<Texture2D>($"res://Art/units/battle_{name}.png");
    }

    /// <summary>Shows the divisions of a session.</summary>
    public void ShowSession(GameSession session, MapCamera camera, IReadOnlyDictionary<PlaceId, Vector2> anchors)
    {
        _session = session;
        _anchors = anchors;
        _flags = session.Countries.ToDictionary(country => country.Id, Flags.Load);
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
                division.Type.IsNaval,
                division.Type.IsAir,
                Next: division.Path.Count > 0 ? division.Path[0] : (PlaceId?)null,
                division.StageHours,
                division.StageHoursLeft,
                division.IsRetreating))
            .Select(group => new Stack([.. group.OrderByDescending(division => _selected.Contains(division.Id))], 0))
            .GroupBy(stack => stack.Divisions[0] is { Location: { IsSea: true } place, Path.Count: 0 } ? place : (PlaceId?)null)
            .SelectMany(group => group.OrderByDescending(stack => stack.Divisions[0].Owner == _session.Player).Select((stack, i) => stack with { Row = group.Key is null ? 0 : i }))
            .OrderBy(stack => stack.Divisions.Any(division => _selected.Contains(division.Id))));
        _enemies = [.. _session.GetCountry(_session.Player).Enemies];
        Arrange();
        _battles.Clear();
        _battles.AddRange(_session.Battles);
        _raids = _session.AirRaids;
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
        var hit = _counters.FindLast(stack => new Rect2(ScreenPosition(stack) - (size / 2), size).HasPoint(position));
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

        if (_arrangedZoom != _camera!.Zoom.X)
        {
            Arrange();
        }

        foreach (var division in _stacks.SelectMany(stack => stack.Divisions)
            .Where(division => division.Path.Count > 0 && _selected.Contains(division.Id)))
        {
            DrawPath(division);
        }

        foreach (var stack in _stacks.Where(stack => stack.Divisions[0] is { IsFighting: true, Path.Count: > 0 }))
        {
            DrawAttack(stack);
        }

        foreach (var raid in _raids)
        {
            DrawRaid(raid);
        }

        DrawRange();
        var screen = GetViewportRect().Grow(UnitCounter.FullSize.X);
        foreach (var stack in _counters)
        {
            var position = ScreenPosition(stack);
            if (screen.HasPoint(position))
            {
                var first = stack.Divisions[0];
                var frame = _selected.Contains(first.Id) ? CounterFrame.Selected
                    : _enemies.Contains(first.Owner) ? CounterFrame.Foe : CounterFrame.Own;
                _art.Draw(this, position, stack.Divisions, _flags[first.Owner], frame, IsFull);
            }
        }

        foreach (var battle in _battles)
        {
            var offset = CounterOffset - new Vector2(0, IsFull ? (UnitCounter.FullSize.Y / 2) + 28 : 32);
            var position = ToScreen(_anchors[battle.Place]) + offset;
            if (screen.HasPoint(position))
            {
                DrawBattle(position, battle);
            }
        }
    }

    /// <summary>Joins counters on land that are too close at the current zoom. Moving the map changes nothing.</summary>
    private void Arrange()
    {
        _arrangedZoom = _camera!.Zoom.X;
        _counters.Clear();
        if (!AreCountersVisible)
        {
            return;
        }

        // The player's own marching divisions stay apart when there is room to see where each one goes.
        var joinable = _stacks.ToLookup(stack => stack.Divisions[0] is { Location.IsSea: false, IsFighting: false } first
            && (first.Path.Count == 0 || !IsFull || first.Owner != _session!.Player));
        Stack[] candidates = [.. joinable[true].OrderBy(stack => stack.Divisions[0].Path.Count > 0)
            .ThenByDescending(stack => stack.Divisions.Count).ThenBy(stack => stack.Divisions[0].Id)];
        var size = IsFull ? UnitCounter.FullSize + new Vector2(6, 18) : UnitCounter.SmallSize * 1.7f;
        var groups = CounterClusters.Join(
            [.. candidates.Select(stack =>
            {
                var position = MapPosition(stack.Divisions[0]) * _arrangedZoom;
                return ((stack.Divisions[0].Owner, stack.Divisions[0].Type.IsAir, _selected.Contains(stack.Divisions[0].Id)), (double)position.X, (double)position.Y);
            })],
            size.X,
            size.Y);
        _counters.AddRange(groups.Select(group => new Stack([.. group.SelectMany(i => candidates[i].Divisions)], 0)));
        _counters.AddRange(joinable[false]);

        // Selected counters lie on top.
        var ordered = _counters.OrderBy(stack => _selected.Contains(stack.Divisions[0].Id)).ToArray();
        _counters.Clear();
        _counters.AddRange(ordered);
    }

    private bool AreCountersVisible => _camera is not null && _camera.Zoom.X >= SmallestZoom;

    private bool IsFull => _camera!.Zoom.X >= FullZoom;

    private void DrawPath(DivisionInfo division)
    {
        var points = new List<Vector2> { MapPosition(division) };
        points.AddRange(division.Path.Select(place => Unwrap(_anchors[place], points[^1])));

        // A way across the date line leaves the map on one side and comes back on the other.
        DrawPath([.. points.Select(ToScreen)]);
        var shift = points[^1].X > 180 ? -360 : points[^1].X < -180 ? 360 : 0;
        if (shift != 0)
        {
            DrawPath([.. points.Select(point => ToScreen(point + new Vector2(shift, 0)))]);
        }
    }

    /// <summary>The same place, moved around the world if that is nearer.</summary>
    private static Vector2 Unwrap(Vector2 place, Vector2 from) =>
        place + new Vector2(place.X - from.X > 180 ? -360 : place.X - from.X < -180 ? 360 : 0, 0);

    private void DrawPath(Vector2[] line)
    {
        DrawPolyline(line, new Color(0, 0, 0, 0.45f), 6, true);
        for (var i = 0; i + 1 < line.Length; i++)
        {
            DrawDashedLine(line[i], line[i + 1], PathColor, 3, 11, true, true);
        }

        var direction = (line[^1] - line[^2]).Normalized() * 12;
        var side = direction.Orthogonal() * 0.6f;
        if (direction != Vector2.Zero)
        {
            DrawColoredPolygon([line[^1] + direction, line[^1] + side, line[^1] - side], PathColor);
        }
    }

    /// <summary>A red arrow points from the attackers towards the province they attack.</summary>
    private void DrawAttack(Stack stack)
    {
        var division = stack.Divisions[0];
        if (division.Path.Count == 0 || division.Path[0].Province is not { } target || _session!.GetProvince(target).Controller == division.Owner)
        {
            return;
        }

        var from = ScreenPosition(stack);
        var to = ToScreen(_anchors[division.Path[0]]);
        var along = to - from;
        if (along.Length() < 1)
        {
            return;
        }

        // The arrow swings out to the side and gets broader towards its tip.
        var tip = from + (along * 0.86f);
        var bend = from.Lerp(tip, 0.5f) + (along.Orthogonal() * 0.16f);
        var width = Mathf.Clamp(along.Length() * 0.11f, 5, 13);
        var left = new List<Vector2>();
        var right = new List<Vector2>();
        const int Steps = 14;
        for (var i = 0; i <= Steps; i++)
        {
            var share = i / (float)Steps * 0.8f;
            var point = from.Lerp(bend, share).Lerp(bend.Lerp(tip, share), share);
            var side = (bend.Lerp(tip, share) - from.Lerp(bend, share)).Normalized().Orthogonal();
            var half = width * (0.45f + (0.55f * i / Steps));
            left.Add(point + (side * half));
            right.Add(point - (side * half));
            if (i == Steps)
            {
                left.Add(point + (side * width * 2.1f));
                right.Add(point - (side * width * 2.1f));
            }
        }

        right.Reverse();
        Vector2[] outline = [.. left, tip, .. right];
        if (Geometry2D.TriangulatePolygon(outline).Length > 0)
        {
            DrawColoredPolygon(outline, AttackColor);
        }

        DrawPolyline([.. outline, outline[0]], AttackOutline, 2, true);
    }

    /// <summary>The attacks of the last day as arcs from the airfield to the target.</summary>
    private void DrawRaid(AirRaidInfo raid)
    {
        var player = _session!.Player;
        var color = raid.Owner == player ? OwnRaid : _enemies.Contains(raid.Owner) ? HostileRaid : OtherRaid;
        var start = _anchors[raid.From];
        var from = ToScreen(start) + CounterOffset + AirfieldOffset;
        var to = ToScreen(Unwrap(_anchors[raid.Target], start));
        var along = to - from;
        if (along.Length() < 12)
        {
            return;
        }

        var bend = from.Lerp(to, 0.5f) + new Vector2(0, -along.Length() * 0.18f);
        const int Steps = 20;
        Vector2[] line = [.. Enumerable.Range(0, Steps + 1).Select(i => from.Lerp(bend, i / (float)Steps).Lerp(bend.Lerp(to, i / (float)Steps), i / (float)Steps))];
        DrawPolyline(line, new Color(0, 0, 0, 0.45f), 5, true);
        DrawPolyline(line, color, 2.5f, true);
        var direction = (line[^1] - line[^2]).Normalized() * 11;
        var side = direction.Orthogonal() * 0.55f;
        DrawColoredPolygon([to, to - direction + side, to - direction - side], color);
    }

    /// <summary>
    /// How far the selected wings of one airfield can attack. The map stretches towards the poles, so it is no exact circle.
    /// </summary>
    private void DrawRange()
    {
        const double KilometresPerDegree = 111.2;
        const int Steps = 72;
        var selected = _stacks.SelectMany(stack => stack.Divisions).Where(division => _selected.Contains(division.Id)).ToArray();
        if (selected.MaxBy(division => division.Type.Range) is not { Type.Range: > 0 and <= MostShownRange, Path.Count: 0 } wing
            || selected.Any(division => division.Location != wing.Location))
        {
            return;
        }

        var anchor = _anchors[wing.Location];
        if (MapProjection.Unproject(anchor.X, anchor.Y) is not { } center)
        {
            return;
        }

        var angle = double.DegreesToRadians(wing.Type.Range / KilometresPerDegree);
        var latitude = double.DegreesToRadians((double)center.Latitude / GeoPoint.UnitsPerDegree);
        var points = new Vector2[Steps + 1];
        for (var i = 0; i <= Steps; i++)
        {
            var bearing = Math.Tau * i / Steps;
            var other = Math.Asin((Math.Sin(latitude) * Math.Cos(angle)) + (Math.Cos(latitude) * Math.Sin(angle) * Math.Cos(bearing)));
            var turn = Math.Atan2(
                Math.Sin(bearing) * Math.Sin(angle) * Math.Cos(latitude), Math.Cos(angle) - (Math.Sin(latitude) * Math.Sin(other)));
            var (x, y) = MapProjection.Project(anchor.X + double.RadiansToDegrees(turn), double.RadiansToDegrees(other));
            points[i] = ToScreen(new Vector2((float)x, (float)y));
        }

        DrawPolyline(points, new Color(0, 0, 0, 0.5f), 5, true);
        DrawPolyline(points, PathColor, 2, true);
    }

    /// <summary>A round badge shows the chances of the attackers. It is green when the player's side is ahead, red when not.</summary>
    private void DrawBattle(Vector2 position, BattleInfo battle)
    {
        const float Radius = 26;
        var player = _session!.Player;
        var chance = battle.Defender == player ? 100 - battle.AttackerSharePercent : battle.AttackerSharePercent;
        var badge = battle.Attacker != player && battle.Defender != player ? _badges[2] : chance >= 50 ? _badges[0] : _badges[1];
        var scale = IsFull ? 1f : 0.72f;
        DrawTextureRect(badge, new Rect2(position - (new Vector2(Radius, Radius) * scale), new Vector2(Radius, Radius) * 2 * scale), false);
        DrawString(
            _font, position + new Vector2(-Radius, 6), $"{chance}", HorizontalAlignment.Center, Radius * 2, IsFull ? 17 : 14, Colors.White);
    }

    private Vector2 ScreenPosition(Stack stack)
    {
        var offset = CounterOffset;
        if (stack.Divisions[0] is { Type.IsAir: true, Path.Count: 0 })
        {
            offset += AirfieldOffset;
        }

        offset.Y += stack.Row * (IsFull ? UnitCounter.FullSize.Y + 22 : UnitCounter.SmallSize.Y + 14);
        return (ToScreen(MapPosition(stack.Divisions[0])) + offset).Round();
    }

    /// <summary>Counters stand above the name of the province, if it is shown.</summary>
    private Vector2 CounterOffset => new(0, IsFull ? -(UnitCounter.FullSize.Y / 2) - 18 : _camera!.Zoom.X >= MapLabels.ProvinceZoom ? -26 : 0);

    /// <summary>Airfields lie beside the troops.</summary>
    private Vector2 AirfieldOffset => new(IsFull ? UnitCounter.FullSize.X + 10 : UnitCounter.SmallSize.X + 6, 0);

    private Vector2 MapPosition(DivisionInfo division)
    {
        var from = _anchors[division.Location];
        if (division.Path.Count == 0)
        {
            return from;
        }

        var position = from.Lerp(Unwrap(_anchors[division.Path[0]], from), 1 - (division.StageHoursLeft / (float)division.StageHours));
        return position with { X = Mathf.Wrap(position.X, -180f, 180f) };
    }

    private Vector2 ToScreen(Vector2 mapPosition) => (mapPosition - _camera!.VisibleArea.Position) * _camera.Zoom;

    /// <summary>Divisions with a common counter. Counters of several countries in a sea zone stand in rows.</summary>
    private sealed record Stack(IReadOnlyList<DivisionInfo> Divisions, int Row);
}
