using Godot;
using WorldDominion.Client.Map;

namespace WorldDominion.Client.Ui;

/// <summary>The whole world in a corner. It shows which part is visible, and a click moves the map there.</summary>
internal sealed partial class Minimap : PanelContainer
{
    /// <summary>Two pixels for each one on the screen, so that the picture stays sharp on fine displays.</summary>
    private const int Detail = 2;

    private readonly Control _frame = new() { ClipContents = true };
    private SubViewport _viewport = null!;
    private MapCamera _camera = null!;
    private Rect2 _world;

    /// <summary>Connects the picture with the map.</summary>
    public void Attach(MapView map)
    {
        _camera = map.Camera;
        _world = MapView.WorldArea();
        var width = CustomMinimumSize.X - 6;
        var size = new Vector2(width, Mathf.Round(width * _world.Size.Y / _world.Size.X));
        _viewport = new SubViewport
        {
            World2D = map.GetWorld2D(),
            Size = (Vector2I)(size * Detail),
            CanvasCullMask = MapView.MinimapLayer,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
        };
        AddChild(_viewport);
        _viewport.AddChild(new Camera2D { Position = _world.GetCenter(), Zoom = Vector2.One * (size.X * Detail / _world.Size.X) });
        var picture = new TextureRect
        {
            Texture = _viewport.GetTexture(),
            CustomMinimumSize = size,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        };
        AddChild(picture);
        AddChild(_frame);
        _frame.Draw += DrawVisibleArea;
        _frame.GuiInput += OnInput;
        _camera.ViewChanged += _frame.QueueRedraw;
        map.Repainted += Repaint;
    }

    /// <summary>Takes a new picture of the map.</summary>
    private void Repaint() => _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;

    private void DrawVisibleArea()
    {
        var scale = _frame.Size / _world.Size;
        var visible = _camera.VisibleArea;
        var box = new Rect2((visible.Position - _world.Position) * scale, visible.Size * scale);
        _frame.DrawRect(box.Grow(1), new Color(0, 0, 0, 0.8f), false, 1);
        _frame.DrawRect(box, new Color("ffe08a"), false, 2);
    }

    private void OnInput(InputEvent @event)
    {
        if (@event is InputEventMouse mouse && (mouse.ButtonMask & MouseButtonMask.Left) != 0)
        {
            _camera.MoveTo(_world.Position + (mouse.Position * _world.Size / _frame.Size));
            _frame.AcceptEvent();
        }
    }
}
