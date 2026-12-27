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

/// <summary>
/// The state that all systems share. Everything that several of them do, such as taking a province, happens here,
/// so that the lists always fit together. Every pass over a list has a fixed order.
/// </summary>
internal sealed class GameState(
    WorldState world, ProvinceGraph graph, Diplomacy relations, Catalog catalog)
{
    private readonly List<Division>[] _byProvince = [.. world.Provinces.Select(_ => new List<Division>())];
    private readonly Dictionary<CountryId, List<Division>> _byOwner = world.Countries.ToDictionary(country => country.Id, _ => new List<Division>());
    private readonly Dictionary<DivisionId, Division> _byId = [];
    private readonly List<Division> _divisions = [];
    private readonly List<GameEvent> _events = [];
    private readonly SupplyMap _supply = new(world, graph, relations);

    public WorldState World { get; } = world;

    public ProvinceGraph Graph { get; } = graph;

    /// <summary>Who is at war, allied or bound by a treaty. Changes that need consequences go through <see cref="DiplomacyRules"/>.</summary>
    public Diplomacy Relations { get; } = relations;

    /// <summary>Goods and unit types.</summary>
    public Catalog Catalog { get; } = catalog;

    /// <summary>What the provinces of every country yield, by the number of the country.</summary>
    public IndustryMap Industry { get; } = new(world, graph, catalog);

    /// <summary>The economy of every country, by the number of the country.</summary>
    public IReadOnlyList<CountryEconomy> Economies { get; } = [.. world.Countries.Select(_ => new CountryEconomy(catalog.Goods.Count))];

    /// <summary>All divisions, sorted by number.</summary>
    public IReadOnlyList<Division> Divisions => _divisions;

    public SortedDictionary<ArmyGroupId, ArmyGroup> ArmyGroups { get; } = [];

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

    public bool IsAtWar(CountryId a, CountryId b) => Relations.HasWars && Relations.IsAtWar(World.IndexOf(a), World.IndexOf(b));

    public bool IsAllied(CountryId a, CountryId b) => Relations.IsAllied(World.IndexOf(a), World.IndexOf(b));

    /// <summary>Everyone who is at war with a country, sorted by ID.</summary>
    public IEnumerable<CountryId> EnemiesOf(CountryId country)
    {
        var index = World.IndexOf(country);
        return World.Countries.Where((_, other) => Relations.IsAtWar(index, other)).Select(other => other.Id);
    }

    /// <summary>The allies of a country, sorted by ID.</summary>
    public IEnumerable<CountryId> AlliesOf(CountryId country)
    {
        var index = World.IndexOf(country);
        return World.Countries.Where((_, other) => Relations.IsAllied(index, other)).Select(other => other.Id);
    }

    /// <summary>Whether a country or one of its allies holds a province.</summary>
    public bool IsFriendly(CountryId country, int province)
    {
        var (own, controller) = (World.IndexOf(country), World.GetControllerIndex(province));
        return own == controller || Relations.IsAllied(own, controller);
    }

    /// <summary>Troops may enter provinces that their country, an ally or an enemy holds.</summary>
    public bool MayEnter(CountryId country, int province) =>
        IsFriendly(country, province) || Relations.IsAtWar(World.IndexOf(country), World.GetControllerIndex(province));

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

    /// <summary>Puts a division into another province. If an enemy holds it, the division takes it, for an ally if it is the ally's.</summary>
    public void Relocate(Division division, int province)
    {
        _byProvince[division.Location].Remove(division);
        division.Location = province;
        Insert(_byProvince[province], division);
        var controller = World.GetController(province);
        if (IsAtWar(division.Owner, controller))
        {
            var owner = World.GetOwner(province);
            SetController(province, IsAllied(owner, division.Owner) ? owner : division.Owner);
            HasNewConquests = true;
            Report(new ProvinceCaptured(Now, World.Provinces[province].Id, division.Owner, controller));
        }
    }

    public void SetController(int province, CountryId country)
    {
        ForgetSupply(World.GetController(province));
        ForgetSupply(country);
        World.SetController(province, country);
        Industry.Forget();
    }

    public void SetOwner(int province, CountryId country)
    {
        ForgetSupply(World.GetOwner(province));
        ForgetSupply(country);
        World.SetOwner(province, country);
        Industry.Forget();
    }

    /// <summary>Changes the number of factories in a province.</summary>
    public void SetIndustry(int province, int factories)
    {
        // Industry is a source of supplies as well.
        ForgetSupply(World.GetController(province));
        World.SetIndustry(province, factories);
        Industry.Forget();
    }

    /// <summary>A country builds only where it is at home and nobody else is in control.</summary>
    public bool CanBuildIn(CountryId country, int province) =>
        World.GetOwner(province) == country && World.GetController(province) == country
        && World.GetIndustry(province) < World.GetMaxIndustry(province);

    /// <summary>Kilometres between the capitals of two countries, given by number.</summary>
    public int GetCapitalDistance(int a, int b) => Graph.GetDirectDistance(
        World.IndexOf(World.Countries[a].CapitalProvince), World.IndexOf(World.Countries[b].CapitalProvince));

    /// <summary>Must be called when an alliance begins or ends.</summary>
    public void ForgetAllSupply() => _supply.Clear();

    /// <summary>How well troops of the holder are supplied in a province, from 0 to 100.</summary>
    public int GetSupply(Division division) => _supply.Get(division.Owner, division.Location);

    /// <summary>Sends a division on its way.</summary>
    /// <param name="division">The division.</param>
    /// <param name="target">Where it shall go.</param>
    /// <param name="avoidsEnemies">Whether it stays in the provinces of its side.</param>
    /// <returns>False if there is no way.</returns>
    public bool TryOrder(Division division, int target, bool avoidsEnemies = false)
    {
        var path = Graph.FindPath(division.Location, target, province =>
            avoidsEnemies ? IsFriendly(division.Owner, province) : MayEnter(division.Owner, province));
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
    /// Lets a beaten division fall back to the nearest neighbouring province of its side that no enemy attacks.
    /// Without such a province it is surrounded and ceases to exist.
    /// </summary>
    public void Retreat(Division division)
    {
        Stop(division);
        var (best, bestKey) = (-1, (Threatened: true, Kilometres: int.MaxValue));
        foreach (var link in Graph.GetNeighbours(division.Location))
        {
            var key = (Threatened: IsUnderAttack(link.Province), link.Kilometres);
            if (IsFriendly(division.Owner, link.Province) && key.CompareTo(bestKey) < 0)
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
        Economies[World.IndexOf(division.Owner)].Fallen += division.Type.Soldiers;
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

    /// <summary>Whether a country still has provinces.</summary>
    public bool IsAlive(CountryId country)
    {
        for (var province = 0; province < World.Provinces.Count; province++)
        {
            if (World.GetOwner(province) == country)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Supplies also come through the provinces of allies.</summary>
    private void ForgetSupply(CountryId country)
    {
        _supply.Forget(country);
        foreach (var ally in AlliesOf(country))
        {
            _supply.Forget(ally);
        }
    }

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
}
