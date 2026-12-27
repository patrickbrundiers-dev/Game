using Godot;

namespace WorldDominion.Client.Map;

/// <summary>Moves and zooms the map: mouse wheel, dragging with the right or middle button, arrow keys or WASD.</summary>
public partial class MapCamera : Camera2D
{
    private const float ZoomStep = 1.2f;
    private const float LargestZoom = 400f;
    private const float KeyboardSpeed = 900f;

    private Rect2 _world = new(-180, -132, 360, 264);

    /// <summary>Raised after every change of position, zoom or window size.</summary>
    public event Action? ViewChanged;

    /// <summary>The visible part of the map in map coordinates.</summary>
    public Rect2 VisibleArea
    {
        get
        {
            var size = GetViewportRect().Size / Zoom;
            return new Rect2(Position - (size / 2), size);
        }
    }

    public override void _Ready() => GetViewport().SizeChanged += ApplyLimits;

    public override void _ExitTree() => GetViewport().SizeChanged -= ApplyLimits;

    /// <summary>Shows an area as large as possible.</summary>
    public void ShowArea(Rect2 area)
    {
        var size = GetViewportRect().Size;
        Zoom = Vector2.One * Mathf.Min(size.X / area.Size.X, size.Y / area.Size.Y);
        Position = area.GetCenter();
        ApplyLimits();
    }

    /// <summary>Moves to a point in map coordinates and keeps the zoom.</summary>
    public void MoveTo(Vector2 center)
    {
        Position = center;
        ApplyLimits();
    }

    /// <summary>Limits movement to this area.</summary>
    public void SetWorld(Rect2 world)
    {
        _world = world;
        ApplyLimits();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp } wheel:
                ZoomAt(wheel.Position, ZoomStep);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown } wheel:
                ZoomAt(wheel.Position, 1 / ZoomStep);
                break;
            case InputEventMouseMotion motion when (motion.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0:
                Position -= motion.Relative / Zoom;
                ApplyLimits();
                break;
        }
    }

    public override void _Process(double delta)
    {
        var direction = Input.GetVector("map_left", "map_right", "map_up", "map_down");
        if (direction != Vector2.Zero)
        {
            Position += direction * KeyboardSpeed * (float)delta / Zoom;
            ApplyLimits();
        }
    }

    /// <summary>Changes the zoom while the point under the cursor stays where it is.</summary>
    public void ZoomAt(Vector2 screenPosition, float factor)
    {
        var offset = screenPosition - (GetViewportRect().Size / 2);
        var before = Position + (offset / Zoom);
        Zoom *= factor;
        ClampZoom();
        Position = before - (offset / Zoom);
        ApplyLimits();
    }

    private void ClampZoom()
    {
        // Zoomed out completely, the world fills the window without empty borders.
        var size = GetViewportRect().Size;
        var smallest = Mathf.Max(size.X / _world.Size.X, size.Y / _world.Size.Y);
        Zoom = Vector2.One * Mathf.Clamp(Zoom.X, smallest, Mathf.Max(smallest, LargestZoom));
    }

    private void ApplyLimits()
    {
        ClampZoom();
        var half = GetViewportRect().Size / Zoom / 2;
        Position = Position.Clamp(_world.Position + half, _world.End - half);
        ForceUpdateScroll();
        ViewChanged?.Invoke();
    }
}
