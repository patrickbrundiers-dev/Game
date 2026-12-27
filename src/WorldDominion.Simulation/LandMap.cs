using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// What terrain, weather, rivers and fortifications do to troops. All of it helps the defender: the attacker loses a part of
/// his power, and marches take longer. The weather follows the calendar, so that nothing of it has to be saved.
/// </summary>
internal sealed class LandMap
{
    /// <summary>Attackers never lose more than this.</summary>
    private const int MostPenalty = 80;

    private readonly WorldState _world;
    private readonly LandDefinition? _land;
    private readonly TerrainDefinition?[] _terrains;
    private readonly WeatherDefinition?[] _weathers = new WeatherDefinition?[3];
    private readonly HashSet<(int, int)> _rivers = [];

    public LandMap(WorldData scenario, WorldState world)
    {
        (_world, _land) = (world, scenario.Land);
        var known = (_land?.Terrains ?? []).ToDictionary(terrain => terrain.Id);
        _terrains = [.. world.Provinces.Select(province => province.Terrain is { } id ? known.GetValueOrDefault(id) : null)];
        foreach (var weather in _land?.Weathers ?? [])
        {
            _weathers[(int)weather.Ground] = weather;
        }

        foreach (var (first, second) in _land?.Rivers ?? [])
        {
            _rivers.Add(Order(world.IndexOf(first), world.IndexOf(second)));
        }
    }

    public FortificationDefinition? Fortification => _land?.Fortification;

    public int MostLevels => _land?.Fortification.MostLevels ?? 0;

    /// <summary>What the worst weather makes of a march, in percent of the time on dry ground.</summary>
    public int MostMarchPercent => _weathers.Max(weather => Math.Max(100, weather?.MarchPercent ?? 100));

    public TerrainDefinition? GetTerrain(int province) => _terrains[province];

    public GroundCondition GetGround(int province, GameTime time) =>
        _world.Provinces[province].Climate is { Length: 12 } climate
            ? climate[time.ToDateTime().Month - 1] switch
            {
                'S' => GroundCondition.Snow,
                'M' => GroundCondition.Mud,
                _ => GroundCondition.Dry,
            }
            : GroundCondition.Dry;

    public WeatherDefinition? GetWeather(int province, GameTime time) => _weathers[(int)GetGround(province, time)];

    /// <summary>The provinces behind a large river, sorted.</summary>
    public IEnumerable<int> GetRivers(int province) =>
        _rivers.Where(river => river.Item1 == province || river.Item2 == province)
            .Select(river => river.Item1 == province ? river.Item2 : river.Item1).Order();

    /// <summary>What is left of the power of a division that attacks a province, in percent.</summary>
    /// <param name="from">The place it comes from.</param>
    /// <param name="province">The province it attacks.</param>
    /// <param name="hasVehicles">Whether it needs fuel every day.</param>
    /// <param name="time">Decides about the weather.</param>
    public int GetAttackPercent(int from, int province, bool hasVehicles, GameTime time)
    {
        if (_land is null)
        {
            return 100;
        }

        var terrain = _terrains[province];
        var penalty = (terrain?.AttackPenalty ?? 0)
            + (hasVehicles ? terrain?.VehiclePenalty ?? 0 : 0)
            + (GetWeather(province, time)?.AttackPenalty ?? 0)
            + (_rivers.Contains(Order(from, province)) ? _land.RiverPenalty : 0)
            + (_world.GetFortification(province) * _land.Fortification.PenaltyPerLevel);
        return 100 - Math.Min(MostPenalty, penalty);
    }

    /// <summary>The length of a march from the centre of one province to the next one, as if all of it were on open land.</summary>
    public int GetEffort(int from, int to, int kilometres) =>
        Math.Max(1, kilometres * ((_terrains[from]?.MarchPercent ?? 100) + (_terrains[to]?.MarchPercent ?? 100)) / 200);

    private static (int, int) Order(int a, int b) => a < b ? (a, b) : (b, a);
}
