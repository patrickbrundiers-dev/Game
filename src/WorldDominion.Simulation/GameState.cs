using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>An army group in the running simulation.</summary>
internal sealed class ArmyGroup(ArmyGroupId id, CountryId owner, int number)
{
    public ArmyGroupId Id { get; } = id;

    public CountryId Owner { get; } = owner;

    public int Number { get; } = number;

    public ArmyGroupOrder Order { get; set; }

    public CountryId? Target { get; set; }
}

/// <summary>What a country produces.</summary>
internal sealed class Production
{
    public int FormedDivisions { get; set; }

    public List<ProductionItem> Queue { get; } = [];
}

/// <summary>
/// The state that all systems share. Everything that several of them do, such as taking a province, happens here,
/// so that the lists always fit together. Every pass over a list has a fixed order.
/// </summary>
internal sealed class GameState(WorldState world, ProvinceGraph graph, IReadOnlyDictionary<UnitTypeId, UnitTypeDefinition> unitTypes)
{
    private readonly List<Division>[] _byProvince = [.. world.Provinces.Select(_ => new List<Division>())];
    private readonly Dictionary<CountryId, List<Division>> _byOwner = world.Countries.ToDictionary(country => country.Id, _ => new List<Division>());
    private readonly Dictionary<DivisionId, Division> _byId = [];
    private readonly List<Division> _divisions = [];
    private readonly SortedSet<(CountryId First, CountryId Second)> _wars = [];
    private readonly List<GameEvent> _events = [];
    private readonly SupplyMap _supply = new(world, graph);

    public WorldState World { get; } = world;

    public ProvinceGraph Graph { get; } = graph;

    public IReadOnlyDictionary<UnitTypeId, UnitTypeDefinition> UnitTypes { get; } = unitTypes;

    /// <summary>All divisions, sorted by number.</summary>
    public IReadOnlyList<Division> Divisions => _divisions;

    public SortedDictionary<ArmyGroupId, ArmyGroup> ArmyGroups { get; } = [];

    public SortedDictionary<CountryId, Production> Production { get; } = [];

    public IReadOnlyCollection<(CountryId First, CountryId Second)> Wars => _wars;

    public DivisionId NextDivision { get; set; }

    public ArmyGroupId NextArmyGroup { get; set; }

    /// <summary>Set when a province changed hands and cleared once the consequences are drawn.</summary>
    public bool HasNewConquests { get; set; }

    /// <summary>The time at which the results of the current tick become visible.</summary>
    public GameTime Now { get; set; }

    public void Report(GameEvent happened) => _events.Add(happened);

    public GameEvent[] TakeEvents()
    {
        GameEvent[] events = [.. _events];
        _events.Clear();
        return events;
    }

    public Division? FindDivision(DivisionId id) => _byId.GetValueOrDefault(id);

    public bool IsAtWar(CountryId a, CountryId b) => _wars.Count > 0 && a != b && _wars.Contains(Pair(a, b));

    public void AddWar(CountryId a, CountryId b) => _wars.Add(Pair(a, b));

    /// <summary>Everyone who is at war with a country, sorted by ID.</summary>
    public IEnumerable<CountryId> EnemiesOf(CountryId country) => _wars
        .Where(war => war.First == country || war.Second == country)
        .Select(war => war.First == country ? war.Second : war.First)
        .Order();

    /// <summary>Troops may enter provinces that their country or an enemy holds.</summary>
    public bool MayEnter(CountryId country, int province)
    {
        var controller = World.GetController(province);
        return controller == country || IsAtWar(country, controller);
    }

    /// <summary>The divisions in a province, sorted by number.</summary>
    public IReadOnlyList<Division> DivisionsIn(int province) => _byProvince[province];

    /// <summary>The divisions of a country, sorted by number.</summary>
    public IReadOnlyList<Division> ArmyOf(CountryId country) => _byOwner[country];

    /// <summary>Whether enemies of a country defend a province. Retreating divisions no longer do.</summary>
    public bool IsDefended(int province, CountryId against)
    {
        foreach (var division in _byProvince[province])
        {
            if (!division.IsRetreating && IsAtWar(division.Owner, against))
            {
                return true;
            }
        }

        return false;
    }

    /// <returns>False if the number is taken.</returns>
    public bool TryAdd(Division division)
    {
        if (!_byId.TryAdd(division.Id, division))
        {
            return false;
        }

        Insert(_divisions, division);
        Insert(_byOwner[division.Owner], division);
        Insert(_byProvince[division.Location], division);
        return true;
    }

    public void Remove(Division division)
    {
        _byId.Remove(division.Id);
        _divisions.Remove(division);
        _byOwner[division.Owner].Remove(division);
        _byProvince[division.Location].Remove(division);
    }

    /// <summary>Puts a division into another province. If an enemy holds it, the division takes it.</summary>
    public void Relocate(Division division, int province)
    {
        _byProvince[division.Location].Remove(division);
        division.Location = province;
        Insert(_byProvince[province], division);
        var controller = World.GetController(province);
        if (IsAtWar(division.Owner, controller))
        {
            SetController(province, division.Owner);
            HasNewConquests = true;
            Report(new ProvinceCaptured(Now, World.Provinces[province].Id, division.Owner, controller));
        }
    }

    public void SetController(int province, CountryId country)
    {
        _supply.Forget(World.GetController(province));
        _supply.Forget(country);
        World.SetController(province, country);
    }

    public void SetOwner(int province, CountryId country)
    {
        _supply.Forget(World.GetOwner(province));
        _supply.Forget(country);
        World.SetOwner(province, country);
    }

    /// <summary>How well troops of the holder are supplied in a province, from 0 to 100.</summary>
    public int GetSupply(Division division) => _supply.Get(division.Owner, division.Location);

    /// <summary>Sends a division on its way.</summary>
    /// <returns>False if there is no way.</returns>
    public bool TryOrder(Division division, int target)
    {
        var path = Graph.FindPath(division.Location, target, province => MayEnter(division.Owner, province));
        if (path is null)
        {
            return false;
        }

        // Whoever keeps marching to the same neighbour does not start again.
        var keepsStage = division.Path.TryPeek(out var next) && path.Count > 0 && path[0] == next;
        division.Path = new Queue<int>(path);
        if (!keepsStage)
        {
            division.StageHoursLeft = StageHours(division);
        }

        return true;
    }

    public int StageHours(Division division) => division.Path.TryPeek(out var next)
        ? division.HoursFor(Graph.GetDistance(division.Location, next))
        : 0;

    /// <summary>Lets a division stand where it is.</summary>
    public static void Stop(Division division)
    {
        division.Path.Clear();
        division.StageHoursLeft = 0;
        division.IsRetreating = false;
    }

    /// <summary>
    /// Lets a beaten division fall back to the nearest neighbouring province of its country that no enemy attacks.
    /// Without such a province it is surrounded and ceases to exist.
    /// </summary>
    public void Retreat(Division division)
    {
        Stop(division);
        var (best, bestKey) = (-1, (Threatened: true, Kilometres: int.MaxValue));
        foreach (var link in Graph.GetNeighbours(division.Location))
        {
            var key = (Threatened: IsUnderAttack(link.Province), link.Kilometres);
            if (World.GetController(link.Province) == division.Owner && key.CompareTo(bestKey) < 0)
            {
                (best, bestKey) = (link.Province, key);
            }
        }

        if (best < 0)
        {
            Destroy(division);
            return;
        }

        division.Path.Enqueue(best);
        division.StageHoursLeft = StageHours(division);
        division.IsRetreating = true;
        Report(new DivisionRetreated(Now, division.Id, World.Provinces[division.Location].Id));
    }

    public void Destroy(Division division)
    {
        Remove(division);
        Report(new DivisionDestroyed(Now, division.Name, division.Owner, World.Provinces[division.Location].Id));
    }

    /// <summary>Every country whose provinces touch the chosen provinces of this one, sorted by ID.</summary>
    public CountryId[] FindNeighbours(CountryId country, Func<int, bool> filter)
    {
        var own = World.IndexOf(country);
        var touched = new bool[World.Countries.Count];
        for (var province = 0; province < World.Provinces.Count; province++)
        {
            if (World.GetControllerIndex(province) == own && filter(province))
            {
                foreach (var link in Graph.GetNeighbours(province))
                {
                    touched[World.GetControllerIndex(link.Province)] = true;
                }
            }
        }

        touched[own] = false;
        return [.. World.Countries.Where((_, i) => touched[i]).Select(other => other.Id)];
    }

    /// <summary>Total fighting power of a country's army.</summary>
    public long PowerOf(CountryId country)
    {
        var power = 0L;
        foreach (var division in ArmyOf(country))
        {
            power += division.Power;
        }

        return power;
    }

    public void EndWars(CountryId country) => _wars.RemoveWhere(war => war.First == country || war.Second == country);

    private bool IsUnderAttack(int province)
    {
        foreach (var link in Graph.GetNeighbours(province))
        {
            foreach (var division in _byProvince[link.Province])
            {
                if (!division.IsRetreating
                    && division.Path.TryPeek(out var next)
                    && next == province
                    && IsAtWar(division.Owner, World.GetController(province)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Keeps lists sorted by number, so that their order does not depend on who came first.</summary>
    private static void Insert(List<Division> list, Division division)
    {
        var index = list.Count;
        while (index > 0 && list[index - 1].Id > division.Id)
        {
            index--;
        }

        list.Insert(index, division);
    }

    private static (CountryId, CountryId) Pair(CountryId a, CountryId b) => a < b ? (a, b) : (b, a);
}
