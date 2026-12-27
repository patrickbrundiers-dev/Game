using Godot;
using WorldDominion.Application;
using WorldDominion.Application.Map;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Map;

/// <summary>
/// The materials of land and sea. The glow of the borders is calculated on another thread, because it takes longer than a
/// frame. If provinces change hands in the meantime, only the latest state is calculated next.
/// </summary>
internal sealed class MapTerrain
{
    private const int GlowWidth = 4096;

    private readonly BorderGlow _glow;
    private readonly ImageTexture _texture;
    private Task<byte[]>? _running;
    private int[]? _waiting;

    public MapTerrain(GameSession session, Rect2 world)
    {
        _glow = new BorderGlow(session.Geometries, GlowWidth, world.Position.Y, world.End.Y);
        _texture = ImageTexture.CreateFromImage(Image.CreateEmpty(_glow.Width, _glow.Height, false, Image.Format.R8));

        // Must match the region "europe" in build/art/bake_terrain.py.
        var (left, top) = MapProjection.Project(-12.5, 72);
        var (right, bottom) = MapProjection.Project(46, 33);
        var europe = new Vector4((float)left, (float)top, (float)(right - left), (float)(bottom - top));
        Land = Create(true);
        Sea = Create(false);

        ShaderMaterial Create(bool isLand)
        {
            var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Map/terrain.gdshader") };
            material.SetShaderParameter("world_map", GD.Load<Texture2D>("res://Art/terrain/terrain_world.webp"));
            material.SetShaderParameter("europe_map", GD.Load<Texture2D>("res://Art/terrain/terrain_europe.webp"));
            material.SetShaderParameter("glow", _texture);
            material.SetShaderParameter("world_area", new Vector4(world.Position.X, world.Position.Y, world.Size.X, world.Size.Y));
            material.SetShaderParameter("europe_area", europe);
            material.SetShaderParameter("is_land", isLand);
            return material;
        }
    }

    public ShaderMaterial Land { get; }

    public ShaderMaterial Sea { get; }

    /// <summary>Asks for new borders. The picture follows as soon as it is ready.</summary>
    public void Refresh(GameSession session)
    {
        var numbers = new Dictionary<CountryId, int>();
        _waiting = [.. session.Geometries.Select(geometry =>
        {
            var owner = session.GetProvince(geometry.Province).Owner;
            return numbers.TryGetValue(owner, out var number) ? number : numbers[owner] = numbers.Count;
        })];
        Update();
    }

    /// <summary>Takes over a finished calculation and starts the next one.</summary>
    /// <returns>Whether the picture has changed.</returns>
    public bool Update()
    {
        var hasChanged = false;
        if (_running is { IsCompleted: true } done)
        {
            // Throws if the calculation failed, so that no error is lost.
            _texture.Update(Image.CreateFromData(_glow.Width, _glow.Height, false, Image.Format.R8, done.GetAwaiter().GetResult()));
            _running = null;
            hasChanged = true;
        }

        if (_running is null && _waiting is { } owners)
        {
            _waiting = null;
            _running = Task.Run(() => _glow.Calculate(owners));
        }

        return hasChanged;
    }
}
