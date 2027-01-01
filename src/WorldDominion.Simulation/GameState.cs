using System.Globalization;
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
    WorldState world, ProvinceGraph graph, LandMap land, Diplomacy relations, Catalog catalog, IReadOnlyList<CountryResearch> research,
    IReadOnlyList<CountryEconomy> economies, IReadOnlyList<CountryPolitics?> politics, EventBook events)
{
    private const int SupplyNearHarbour = 75;
    private const int SupplyOnOpenSea = 50;

    /// <summary>Every so many factories at the coast support one more division at sea.</summary>
    private const int FactoriesPerTransport = 4;

    /// <summary>Wings of aircraft for which every province has room. Each factory brings room for another one.</summary>
    private const int LeastWings = 2;

    /// <summary>Kilometres that ships travel per day with troops aboard.</summary>
    private const int TransportSpeed = 500;

    /// <summary>Going aboard or ashore takes a day.</summary>
    private const int HarbourHours = 24;

    /// <summary>So many countries count as great powers if the scenario does not say otherwise.</summary>
    private const int UsualGreatPowers = 6;

    /// <summary>New divisions are numbered from here, so that they never share a name with those of the scenario.</summary>
    private const int FirstNewNumber = 101;

    private readonly List<Division>[] _byPlace = [.. Enumerable.Range(0, graph.Provinces + graph.SeaZones).Select(_ => new List<Division>())];
    private readonly Dictionary<CountryId, List<Division>> _byOwner = world.Countries.ToDictionary(country => country.Id, _ => new List<Division>());
    private readonly Dictionary<DivisionId, Division> _byId = [];
    private readonly List<Division> _divisions = [];
    private readonly List<Division> _wings = [];
    private readonly List<GameEvent> _events = [];
    private IndustryMap? _industry;
    private SupplyMap? _supplyMap;
    private SeaMap? _seaMap;

    public WorldState World { get; } = world;

    public ProvinceGraph Graph { get; } = graph;

    /// <summary>What terrain, weather and fortifications do to troops.</summary>
    public LandMap Land { get; } = land;

    /// <summary>Who is at war, allied or bound by a treaty. Changes that need consequences go through <see cref="DiplomacyRules"/>.</summary>
    public Diplomacy Relations { get; } = relations;

    /// <summary>What countries remember about each other.</summary>
    public MemoryBook Memories { get; } = new(world);

    /// <summary>Events and news.</summary>
    public EventBook Events { get; } = events;

    /// <summary>How restive conquered countries are, by the number of the country. See <see cref="Contracts.Unrest"/>.</summary>
    public int[] Unrest { get; } = new int[world.Countries.Count];

    /// <summary>Who controls the sea.</summary>
    public SeaMap Seas => _seaMap ??= new SeaMap(this);

    /// <summary>Goods and unit types.</summary>
    public Catalog Catalog { get; } = catalog;

    /// <summary>Nuclear weapons and what they left behind.</summary>
    public NuclearBook Nuclear { get; } = new(world);

    /// <summary>What allies have asked each other for.</summary>
    public WishBook Wishes { get; } = new();

    /// <summary>What the provinces of every country yield, by the number of the country.</summary>
    public IndustryMap Industry => _industry ??= new(World, Graph, Catalog, Research, Economies, Politics, Nuclear);

    /// <summary>What every country knows, by the number of the country.</summary>
    public IReadOnlyList<CountryResearch> Research { get; } = research;

    /// <summary>The economy of every country, by the number of the country.</summary>
    public IReadOnlyList<CountryEconomy> Economies { get; } = economies;

    /// <summary>Domestic politics of every country, by the number of the country. All are null if the scenario has no rules for them.</summary>
    public IReadOnlyList<CountryPolitics?> Politics { get; } = politics;

    /// <summary>All divisions, sorted by number.</summary>
    public IReadOnlyList<Division> Divisions => _divisions;

    /// <summary>All wings of aircraft, sorted by number.</summary>
    public IReadOnlyList<Division> Wings => _wings;

    public SortedDictionary<ArmyGroupId, ArmyGroup> ArmyGroups { get; } = [];

    /// <summary>Conquered countries about which their conquerors still have to decide.</summary>
    public SortedDictionary<(CountryId Loser, CountryId Victor), PeaceConference> Conferences { get; } = [];

    /// <summary>A new factory for a country. Better machines make it cheaper.</summary>
    public Bill FactoryBillOf(CountryResearch research) => CheapenFor(research, Catalog.Factory);

    /// <summary>Another level of fortifications for a country.</summary>
    public Bill? FortificationBillOf(CountryResearch research) =>
        Catalog.Fortification is { } bill ? CheapenFor(research, bill) : null;

    private static Bill CheapenFor(CountryResearch research, Bill bill)
    {
        var percent = research.GetPercent(ResearchEffectKind.Construction);
        return percent == 100 ? bill : new Bill(bill.Size, bill.Work * 100 / percent, [.. bill.Goods.Select(amount => amount * 100 / percent)]);
    }

    /// <summary>Whether a country can raise a unit type.</summary>
    public bool CanRaise(CountryId country, UnitTypeDefinition type) => Research[World.IndexOf(country)].Knows(type.Requires);

    public DivisionId NextDivision { get; set; }

    public ArmyGroupId NextArmyGroup { get; set; }

    /// <summary>Set when a province changed hands and cleared once the consequences are drawn.</summary>
    public bool HasNewConquests { get; set; }

    /// <summary>The time at which the results of the current tick become visible.</summary>
    public GameTime Now { get; set; }

    public void Report(GameEvent happened)
    {
        _events.Add(happened);
        NewsDesk.Record(this, happened);
    }

    /// <summary>The numbers of the countries with the strongest industry, the strongest first.</summary>
    public int[] GreatPowers(WorldOrder? order) =>
        [.. Enumerable.Range(0, World.Countries.Count).Where(country => Industry[country].Provinces > 0)
            .OrderByDescending(country => Industry[country].Industry).ThenBy(country => country).Take(order?.GreatPowers ?? UsualGreatPowers)];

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

    /// <summary>Whether a country or one of its allies holds a province. The sea is open to everyone.</summary>
    public bool IsFriendly(CountryId country, int province)
    {
        if (Graph.IsSea(province))
        {
            return true;
        }

        var (own, controller) = (World.IndexOf(country), World.GetControllerIndex(province));
        return own == controller || Relations.IsAllied(own, controller);
    }

    /// <summary>Troops may enter provinces that their country, an ally or an enemy holds.</summary>
    public bool MayEnter(CountryId country, int province) =>
        IsFriendly(country, province) || Relations.IsAtWar(World.IndexOf(country), World.GetControllerIndex(province));

    /// <summary>The divisions in a province or sea zone, sorted by number.</summary>
    public IReadOnlyList<Division> DivisionsIn(int province) => _byPlace[province];

    /// <summary>The divisions of a country, sorted by number.</summary>
    public IReadOnlyList<Division> ArmyOf(CountryId country) => _byOwner[country];

    /// <summary>
    /// Whether enemies of a country defend a province. Retreating divisions no longer do. Nobody defends the sea like that,
    /// because ships meet inside a zone.
    /// </summary>
    public bool IsDefended(int province, CountryId against)
    {
        if (Graph.IsSea(province))
        {
            return false;
        }

        foreach (var division in _byPlace[province])
        {
            if (division.Type.IsLand && !division.IsRetreating && IsAtWar(division.Owner, against))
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
        if (division.Type.IsAir)
        {
            Insert(_wings, division);
        }

        Insert(_byPlace[division.Location], division);
        return true;
    }

    /// <summary>Raises a new division with the next free number and name.</summary>
    public Division Form(CountryId country, UnitTypeDefinition type, int place)
    {
        var index = World.IndexOf(country);
        var number = (FirstNewNumber + Economies[index].FormedDivisions++).ToString(CultureInfo.InvariantCulture);
        var division = new Division(
            NextDivision, $"{number}. {type.DivisionName}", $"{number}. {type.DivisionShortName}", type, country, place, Research[index]);
        NextDivision = new DivisionId(NextDivision.Value + 1);
        TryAdd(division);
        return division;
    }

    /// <summary>Lets a division fight for another country, or return from there. It needs some time until it is ready again.</summary>
    /// <param name="division">The division.</param>
    /// <param name="owner">Who leads it from now on.</param>
    /// <param name="origin">Who sent it, if it consists of volunteers.</param>
    /// <param name="place">Where it arrives.</param>
    public void Transfer(Division division, CountryId owner, CountryId? origin, int place)
    {
        Remove(division);
        TryAdd(new Division(
            division.Id, division.Name, division.ShortName, division.Type, owner, place, Research[World.IndexOf(origin ?? owner)], origin)
        {
            Strength = division.Strength,
            Organisation = 0,
        });
    }

    public void Remove(Division division)
    {
        _byId.Remove(division.Id);
        _divisions.Remove(division);
        _wings.Remove(division);
        _byOwner[division.Owner].Remove(division);
        _byPlace[division.Location].Remove(division);
    }

    /// <summary>Puts a division into another province or sea zone. If an enemy holds it, the division takes it, for an ally if it is the ally's.</summary>
    public void Relocate(Division division, int province)
    {
        _byPlace[division.Location].Remove(division);
        division.Location = province;
        Insert(_byPlace[province], division);
        if (Graph.IsSea(province))
        {
            return;
        }

        var controller = World.GetController(province);
        if (division.Type.IsLand && IsAtWar(division.Owner, controller))
        {
            var owner = World.GetOwner(province);
            SetController(province, IsAllied(owner, division.Owner) ? owner : division.Owner);
            HasNewConquests = true;

            // Half of the works are destroyed in the fight for them.
            World.SetFortification(province, World.GetFortification(province) / 2);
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

    /// <summary>Changes how much of the factories in a province stands still, in thousandths.</summary>
    public void SetDamage(int province, int permille)
    {
        World.SetDamage(province, permille);
        Industry.Forget();
    }

    /// <summary>A country builds only where it is at home and nobody else is in control.</summary>
    public bool CanBuildIn(CountryId country, int province) =>
        World.GetOwner(province) == country && World.GetController(province) == country
        && World.GetIndustry(province) < World.GetMaxIndustry(province);

    /// <summary>Fortifications need no factories, only a province of its own that nobody else holds.</summary>
    public bool CanFortify(CountryId country, int province) =>
        World.GetOwner(province) == country && World.GetController(province) == country
        && World.GetFortification(province) < Land.MostLevels;

    /// <summary>Must be called when an alliance begins or ends.</summary>
    public void ForgetAllSupply() => Supply.Clear();

    /// <summary>How well a division is supplied, from 0 to 100. Warships depend on the next harbour of their side.</summary>
    public int GetSupply(Division division)
    {
        if (!Graph.IsSea(division.Location))
        {
            return Supply.Get(division.Owner, division.Location);
        }

        var zone = Graph.ToZone(division.Location);
        var ports = PortsOf(division.Owner);
        return !division.Type.IsNaval ? SupplyOnOpenSea
            : (ports & (1UL << zone)) != 0 ? 100
            : (ports & Graph.GetSeaLinks(zone)) != 0 ? SupplyNearHarbour
            : SupplyOnOpenSea;
    }

    /// <summary>How well troops of a country would be supplied in a province, from 0 to 100.</summary>
    public int GetSupplyIn(CountryId country, int province) => Supply.Get(country, province);

    /// <summary>Whether a division consists of troops on transports.</summary>
    public bool IsAtSea(Division division) => Graph.IsSea(division.Location) && !division.Type.IsNaval;

    /// <summary>Whether troops are on transports or on their way to them.</summary>
    public bool UsesTransport(Division division) =>
        !division.Type.IsNaval && (Graph.IsSea(division.Location) || division.Path.Any(Graph.IsSea));

    /// <summary>How many more divisions a country can send across the sea now.</summary>
    public int FreeTransportsOf(CountryId country) => TransportsOf(country) - ArmyOf(country).Count(UsesTransport);

    /// <summary>How many divisions a country can have at sea at once. Large harbours need industry.</summary>
    public int TransportsOf(CountryId country) => 1 + (Industry[World.IndexOf(country)].CoastalIndustry / FactoriesPerTransport);

    /// <summary>The sea zones at the coasts of a country and its allies, as the bits of a number.</summary>
    public ulong PortsOf(CountryId country)
    {
        var own = World.IndexOf(country);
        var ports = Industry[own].Ports;
        for (var other = 0; other < World.Countries.Count; other++)
        {
            ports |= Relations.IsAllied(own, other) ? Industry[other].Ports : 0;
        }

        return ports;
    }

    /// <summary>Finds out anew who controls the sea.</summary>
    public void UpdateSeas() => Seas.Update(country => ForgetSupply(World.Countries[country].Id));

    /// <summary>Sends a division on its way.</summary>
    /// <param name="division">The division.</param>
    /// <param name="target">Where it shall go.</param>
    /// <param name="avoidsEnemies">Whether it stays in the provinces of its side.</param>
    /// <returns>Why there is no way, if so.</returns>
    public CommandResult TryOrder(Division division, int target, bool avoidsEnemies = false)
    {
        if (division.Type.IsNaval != Graph.IsSea(target))
        {
            return CommandResult.NoAccess;
        }

        if (division.Type.IsAir)
        {
            return TryTransfer(division, target);
        }

        var check = FindRoute(division, target, avoidsEnemies, out var path);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        // Whoever keeps marching to the same neighbour does not start again.
        var keepsStage = division.Path.TryPeek(out var next) && path.Count > 0 && path[0] == next;
        division.Path = new Queue<int>(path);
        if (!keepsStage)
        {
            division.StageHoursLeft = StageHours(division);
        }

        return CommandResult.Accepted;
    }

    /// <summary>The hours that troops or ships would need to another place, or null if there is no way now.</summary>
    public int? EstimateHours(Division division, int target)
    {
        if (FindRoute(division, target, false, out var path) != CommandResult.Accepted)
        {
            return null;
        }

        var (hours, place) = (0, division.Location);
        foreach (var next in path)
        {
            hours += StageHours(division, place, next);
            place = next;
        }

        return hours;
    }

    private CommandResult FindRoute(Division division, int target, bool avoidsEnemies, out IReadOnlyList<int> route)
    {
        route = [];
        if (target == division.Location)
        {
            return CommandResult.Accepted;
        }

        IReadOnlyList<int>? path = null;
        if (!Graph.IsSea(division.Location))
        {
            path = Graph.FindPath(division.Location, target, CanEnter);
        }

        if (path is null)
        {
            if (!division.Type.IsNaval && !UsesTransport(division) && FreeTransportsOf(division.Owner) <= 0)
            {
                return CommandResult.NoTransports;
            }

            // Closed zones are only used if there is no other way, and never without a player's order.
            var closed = division.Type.IsNaval ? 0 : Seas.BlockedFor(World.IndexOf(division.Owner));
            path = FindSeaPath(place => Graph.IsSea(place) ? (closed & (1UL << Graph.ToZone(place))) == 0 : CanEnter(place))
                ?? (avoidsEnemies ? null : FindSeaPath(place => Graph.IsSea(place) || CanEnter(place)));
        }

        if (path is null)
        {
            return CommandResult.NoPath;
        }

        route = path;
        return CommandResult.Accepted;

        bool CanEnter(int province) => avoidsEnemies ? IsFriendly(division.Owner, province) : MayEnter(division.Owner, province);

        IReadOnlyList<int>? FindSeaPath(Func<int, bool> canEnter) =>
            Graph.FindSeaPath(division.Location, place => place == target, canEnter, LinksFor(division.Owner), division.Type.IsNaval);
    }

    /// <summary>Lets a wing of aircraft fly to another airfield of its side.</summary>
    private CommandResult TryTransfer(Division wing, int target)
    {
        if (!IsFriendly(wing.Owner, target))
        {
            return CommandResult.NoAccess;
        }

        if (target == wing.Location)
        {
            Stop(wing);
            return CommandResult.Accepted;
        }

        var isUnderWay = wing.Path.TryPeek(out var next) && next == target;
        if (!isUnderWay && CountWings(target) >= WingsFor(target))
        {
            return CommandResult.NoAirfield;
        }

        if (!isUnderWay)
        {
            FlyTo(wing, target);
        }

        return CommandResult.Accepted;
    }

    /// <summary>Sends a wing of aircraft on its way, whether there is room or not.</summary>
    public void FlyTo(Division wing, int target)
    {
        wing.Path = new Queue<int>([target]);
        wing.StageHoursLeft = StageHours(wing);
    }

    /// <summary>How many wings of aircraft the airfields of a province have room for.</summary>
    public int WingsFor(int province) => LeastWings + World.GetIndustry(province);

    /// <summary>The wings of aircraft that are in a province or on their way there.</summary>
    public int CountWings(int province)
    {
        var wings = 0;
        foreach (var division in _wings)
        {
            wings += (division.Path.TryPeek(out var next) ? next : division.Location) == province ? 1 : 0;
        }

        return wings;
    }

    public int StageHours(Division division) => division.Path.TryPeek(out var next) ? StageHours(division, division.Location, next) : 0;

    /// <summary>The hours for the next stage at most. A division may have set out in worse weather than today's.</summary>
    public int MostStageHours(Division division) =>
        division.Path.TryPeek(out var next) ? StageHours(division, division.Location, next, Land.MostMarchPercent) : 0;

    /// <summary>Hours that a division needs from one place to the next.</summary>
    public int StageHours(Division division, int from, int to) =>
        StageHours(division, from, to, Graph.IsSea(to) ? 100 : Land.GetWeather(to, Now)?.MarchPercent ?? 100);

    private int StageHours(Division division, int from, int to, int marchPercent)
    {
        if (division.Type.IsAir)
        {
            return division.HoursFor(Graph.GetDirectDistance(from, to));
        }

        if (!Graph.IsSea(from) && !Graph.IsSea(to))
        {
            return Math.Max(1, division.HoursFor(Graph.GetEffort(from, to)) * marchPercent / 100);
        }

        // The way between a harbour and the open sea counts as well, otherwise a stop in a harbour would be a shortcut.
        var kilometres = Graph.GetDirectDistance(from, to);
        return division.Type.IsNaval
            ? division.HoursFor(kilometres)
            : Math.Max(1, kilometres * 24 / TransportSpeed) + (Graph.IsSea(from) && Graph.IsSea(to) ? 0 : HarbourHours);
    }

    /// <summary>Whether a division may take its next step.</summary>
    public bool CanGoTo(Division division, int place)
    {
        if (Graph.IsSea(division.Location) && Graph.IsSea(place))
        {
            return (LinksFor(division.Owner)(Graph.ToZone(division.Location)) & (1UL << Graph.ToZone(place))) != 0;
        }

        return division.IsRetreating || division.Type.IsAir ? IsFriendly(division.Owner, place) : MayEnter(division.Owner, place);
    }

    private Func<int, ulong> LinksFor(CountryId country)
    {
        var own = World.IndexOf(country);
        return zone => Seas.LinksFor(own, zone);
    }

    /// <summary>Lets troops at sea return to the nearest harbour of their side. If there is none, they are lost.</summary>
    public void SailHome(Division division)
    {
        Stop(division);
        if (Graph.FindSeaPath(
            division.Location,
            place => !Graph.IsSea(place),
            place => IsFriendly(division.Owner, place),
            LinksFor(division.Owner)) is not { } path)
        {
            Destroy(division);
            return;
        }

        division.Path = new Queue<int>(path);
        division.StageHoursLeft = StageHours(division);
        division.IsRetreating = true;
    }

    /// <summary>
    /// Lets a beaten squadron leave its sea zone, if possible for a harbour of its side or at least away from the enemy.
    /// </summary>
    private void RetreatAtSea(Division division)
    {
        var ports = PortsOf(division.Owner);
        var links = LinksFor(division.Owner)(Graph.ToZone(division.Location));
        var goals = Enumerable.Range(0, Graph.SeaZones)
            .Where(next => (links & (1UL << next)) != 0)
            .OrderBy(next => Seas.PowersIn(next, division.Owner).Enemies > 0)
            .ThenBy(next => (ports & (1UL << next)) == 0)
            .ThenBy(next => Graph.GetDirectDistance(division.Location, Graph.ToPlace(next)))
            .ToArray();
        if (goals.Length == 0)
        {
            Destroy(division);
            return;
        }

        division.Path.Enqueue(Graph.ToPlace(goals[0]));
        division.StageHoursLeft = StageHours(division);
        division.IsRetreating = true;
        Report(new DivisionRetreated(Now, division.Id, GetPlaceId(division.Location)));
    }

    /// <summary>The ID of a province or sea zone.</summary>
    public PlaceId GetPlaceId(int place) => Graph.IsSea(place) ? World.Seas[Graph.ToZone(place)].Id : World.Provinces[place].Id;

    /// <summary>The number of a province or sea zone.</summary>
    /// <exception cref="ArgumentException">There is no such place.</exception>
    public int IndexOf(PlaceId id) => TryGetIndex(id, out var place) ? place : throw new ArgumentException($"Unknown place {id}.", nameof(id));

    public bool TryGetIndex(PlaceId id, out int place)
    {
        if (id.Province is { } province)
        {
            return World.TryGetIndex(province, out place);
        }

        var zone = World.Seas.TakeWhile(sea => id != sea.Id).Count();
        place = Graph.ToPlace(zone);
        return zone < World.Seas.Count;
    }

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
        if (division.Type.IsNaval)
        {
            RetreatAtSea(division);
            return;
        }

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
        // Volunteers are mourned where they come from.
        var owner = World.IndexOf(division.Origin ?? division.Owner);
        Economies[owner].Fallen += division.Type.Soldiers;
        if (Politics[owner] is { } politics)
        {
            politics.NewFallen += division.Type.Soldiers;
        }

        Remove(division);
        Report(new DivisionDestroyed(Now, division.Name, division.Owner, GetPlaceId(division.Location)));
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

    /// <summary>The troops of a country on land, sorted by number.</summary>
    public IEnumerable<Division> TroopsOf(CountryId country) =>
        ArmyOf(country).Where(division => division.Type.IsLand && !Graph.IsSea(division.Location));

    /// <summary>The warships of a country, sorted by number.</summary>
    public IEnumerable<Division> FleetOf(CountryId country) => ArmyOf(country).Where(division => division.Type.IsNaval);

    /// <summary>Total fighting power of a country's army, without ships and aircraft.</summary>
    public long PowerOf(CountryId country)
    {
        var power = 0L;
        foreach (var division in ArmyOf(country))
        {
            power += division.Type.IsLand ? division.Power : 0;
        }

        return power;
    }

    /// <summary>
    /// The province at the coast where a country builds warships: the capital, or else where most of its industry is.
    /// </summary>
    public int? FindShipyard(CountryId country)
    {
        var capital = World.IndexOf(World.GetCountry(country).CapitalProvince);
        int? best = null;
        for (var province = 0; province < World.Provinces.Count; province++)
        {
            if (Graph.IsCoastal(province) && World.GetOwner(province) == country && World.GetController(province) == country
                && (best is not { } other || province == capital
                    || (other != capital && World.GetIndustry(province) > World.GetIndustry(other))))
            {
                best = province;
            }
        }

        return best;
    }

    /// <summary>New wings of aircraft appear where most of the factories are, as long as there is room.</summary>
    public int? FindAirfield(CountryId country)
    {
        int? best = null;
        for (var province = 0; province < World.Provinces.Count; province++)
        {
            if (World.GetController(province) == country
                && World.GetOwner(province) == country
                && (best is null || World.GetIndustry(province) > World.GetIndustry(best.Value))
                && CountWings(province) < WingsFor(province))
            {
                best = province;
            }
        }

        return best;
    }

    /// <summary>New divisions appear in the capital or, if it is lost, where most of the remaining industry is.</summary>
    public int? FindDepot(CountryDefinition country)
    {
        var capital = World.IndexOf(country.CapitalProvince);
        if (World.GetController(capital) == country.Id)
        {
            return capital;
        }

        int? best = null;
        for (var province = 0; province < World.Provinces.Count; province++)
        {
            if (World.GetController(province) == country.Id
                && World.GetOwner(province) == country.Id
                && (best is null || World.GetIndustry(province) > World.GetIndustry(best.Value)))
            {
                best = province;
            }
        }

        return best;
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

    private SupplyMap Supply => _supplyMap ??= new SupplyMap(World, Graph, Relations, () => Seas);

    /// <summary>Supplies also come through the provinces of allies.</summary>
    private void ForgetSupply(CountryId country)
    {
        Supply.Forget(country);
        foreach (var ally in AlliesOf(country))
        {
            Supply.Forget(ally);
        }
    }

    private bool IsUnderAttack(int province)
    {
        foreach (var link in Graph.GetNeighbours(province))
        {
            foreach (var division in _byPlace[link.Province])
            {
                if (division.Type.IsLand
                    && !division.IsRetreating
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
