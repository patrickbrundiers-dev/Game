using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Leads warships and landings for the computer's countries. Like <see cref="AiSystem"/> it acts only through commands.
/// </summary>
internal sealed class AiNavy(GameState state, CombatSystem combat, WorldOrder? order, Func<GameCommand, CommandResult> execute)
{
    private const int HoursPerDay = 24;

    /// <summary>A country thinks about landings once in this many days.</summary>
    private const int LandingPlanDays = 10;

    /// <summary>No landing is larger than this.</summary>
    private const int LargestLanding = 8;

    /// <summary>Nobody lands where the enemy has more than this many divisions on the same land mass for each one that lands.</summary>
    private const int MostDefendersPerInvader = 4;

    /// <summary>A front overseas gets help until its side has this many divisions for a hundred of the enemy, and some more.</summary>
    private const int WantedFrontPercent = 150;
    private const int LeastFront = 2;

    /// <summary>Share of the army that stays at home, with neighbours that have troops and without.</summary>
    private const int GuardedHomePercent = 67;
    private const int QuietHomePercent = 50;
    private const int LeastAtHome = 2;

    /// <summary>Warships look for a battle if their side is stronger by this much.</summary>
    private const int WantedAdvantagePercent = 130;

    /// <summary>Below these values warships return to a harbour for repairs, and troops are not sent across the sea.</summary>
    private const int LeastOrganisation = DivisionCondition.Full * 6 / 10;
    private const int LeastStrength = DivisionCondition.Full * 6 / 10;

    /// <summary>Weights for choosing the zones that matter most.</summary>
    private const int OwnTransportValue = 20;
    private const int EnemyTransportValue = 10;
    private const int OwnCoastValue = 4;
    private const int EnemyCoastValue = 3;
    private const int EnemyFleetValue = 2;

    /// <summary>Zones below this value are left alone, so that the fleet does not scatter.</summary>
    private const int LeastValue = 5;

    /// <summary>Far zones count less.</summary>
    private const int KilometresPerZonePoint = 1000;

    /// <summary>Coasts with industry are more important, up to a limit.</summary>
    private const int FactoriesPerPoint = 3;
    private const int MostPortValue = 10;

    /// <summary>The coast with the most industry comes first.</summary>
    private const int HomeValue = 1000;

    /// <summary>Weights for choosing where to land. A fight that goes on already is more important than a new one.</summary>
    private const int OwnFrontValue = 400;
    private const int AlliedFrontValue = 300;
    private const int CapitalValue = 100;
    private const int FactoryValue = 10;
    private const int KilometresPerPoint = 100;

    public void Act(CountryId country, GameTime time, int index, List<Theater> theaters)
    {
        LeadFleet(country);
        if (((time.HoursSinceStart / HoursPerDay) + index) % LandingPlanDays == 0 && state.EnemiesOf(country).Any())
        {
            PlanLanding(country, index, theaters);
        }
    }

    /// <summary>In peace the ships stay in their harbours. In war they go where they are needed and strong enough.</summary>
    private void LeadFleet(CountryId country)
    {
        var ships = state.FleetOf(country).Where(ship => !ship.IsRetreating).ToList();
        if (ships.Count == 0)
        {
            return;
        }

        if (!state.EnemiesOf(country).Any())
        {
            ships.ForEach(GoHome);
            return;
        }

        foreach (var ship in ships.Where(ship => ship.Organisation < LeastOrganisation || ship.Strength < LeastStrength).ToArray())
        {
            ships.Remove(ship);
            GoHome(ship);
        }

        // Half of the fleet, or as much as all enemies have, always guards the most important coast.
        var guard = Math.Min(
            ships.Sum(SeaMap.PowerOf) / 2,
            state.Divisions.Where(ship => ship.Type.IsNaval && state.IsAtWar(ship.Owner, country)).Sum(SeaMap.PowerOf));
        int? main = null;
        foreach (var (zone, _) in RateZones(country))
        {
            var (own, enemies) = state.Seas.PowersIn(zone, country);
            enemies = main is null ? Math.Max(enemies, guard * 100 / WantedAdvantagePercent) : enemies;
            var allies = own - ships.Where(ship => ship.Location == state.Graph.ToPlace(zone)).Sum(SeaMap.PowerOf);
            var wanted = Math.Max(1, (enemies * WantedAdvantagePercent / 100) - allies);
            var group = new List<Division>();
            foreach (var ship in ships
                .OrderBy(ship => state.Graph.GetDirectDistance(ship.Location, state.Graph.ToPlace(zone))).ThenBy(ship => ship.Id))
            {
                if (wanted <= 0)
                {
                    break;
                }

                group.Add(ship);
                wanted -= SeaMap.PowerOf(ship);
            }

            if (wanted > 0)
            {
                continue;
            }

            main ??= zone;
            foreach (var ship in group)
            {
                ships.Remove(ship);
                Send(ship, zone);
            }

            if (ships.Count == 0)
            {
                return;
            }
        }

        foreach (var ship in ships)
        {
            if (main is { } zone)
            {
                Send(ship, zone);
            }
            else
            {
                GoHome(ship);
            }
        }
    }

    /// <summary>The zones that matter in a war, the most important first.</summary>
    private IEnumerable<(int Zone, int Value)> RateZones(CountryId country)
    {
        var own = state.World.IndexOf(country);
        var values = new int[state.Graph.SeaZones];
        foreach (var division in state.Divisions)
        {
            var isOwn = division.Owner == country || state.IsAllied(division.Owner, country);
            if (!isOwn && !state.IsAtWar(division.Owner, country))
            {
                continue;
            }

            if (state.UsesTransport(division))
            {
                foreach (var place in division.Path.Prepend(division.Location).Where(state.Graph.IsSea))
                {
                    values[state.Graph.ToZone(place)] += isOwn ? OwnTransportValue : EnemyTransportValue;
                }
            }
            else if (!isOwn && division.Type.IsNaval)
            {
                values[state.Graph.ToZone(division.Location)] += EnemyFleetValue;
            }
        }

        // Enemy coasts are watched only near the own ones, so that fleets do not sail around the world.
        var home = state.Industry[own].Ports;
        for (var zone = 0; zone < values.Length; zone++)
        {
            home |= (state.Industry[own].Ports & (1UL << zone)) != 0 ? state.Seas.LinksFor(own, zone) : 0;
        }

        for (var other = 0; other < state.World.Countries.Count; other++)
        {
            var isEnemy = state.Relations.IsAtWar(own, other);
            for (var zone = 0; zone < values.Length && (isEnemy || other == own); zone++)
            {
                if ((state.Industry[other].Ports & home & (1UL << zone)) != 0)
                {
                    values[zone] += isEnemy ? EnemyCoastValue : OwnCoastValue + (int)Math.Min(MostPortValue, PortValue(zone));
                }
            }
        }

        long PortValue(int zone) => state.Graph.GetCoasts(zone)
            .Where(province => state.World.GetControllerIndex(province) == own)
            .Sum(province => (long)state.World.GetIndustry(province)) / FactoriesPerPoint;

        var capital = state.World.IndexOf(state.World.GetCountry(country).CapitalProvince);
        var ports = Enumerable.Range(0, values.Length).Select(PortValue).ToArray();
        if (ports.Max() is > 0 and var largest)
        {
            values[Array.IndexOf(ports, largest)] += HomeValue;
        }

        return values.Select((value, zone) => (Zone: zone, Value: value))
            .Where(entry => entry.Value > 0)
            .Select(entry => (entry.Zone, Value: entry.Value
                - (state.Graph.GetDirectDistance(capital, state.Graph.ToPlace(entry.Zone)) / KilometresPerZonePoint)))
            .Where(entry => entry.Value >= LeastValue)
            .OrderByDescending(entry => entry.Value).ThenBy(entry => entry.Zone);
    }

    private void Send(Division ship, int zone)
    {
        var place = state.Graph.ToPlace(zone);
        if ((ship.Path.Count > 0 ? ship.Path.Last() : ship.Location) != place)
        {
            execute(new MoveDivision(ship.Owner, ship.Id, state.GetPlaceId(place)));
        }
    }

    /// <summary>Sends a ship to the nearest harbour that no stronger enemy watches.</summary>
    private void GoHome(Division ship)
    {
        var safe = state.PortsOf(ship.Owner) & ~state.Seas.BlockedFor(state.World.IndexOf(ship.Owner));
        var goal = Enumerable.Range(0, state.Graph.SeaZones)
            .Where(zone => (safe & (1UL << zone)) != 0)
            .OrderBy(zone => state.Graph.GetDirectDistance(ship.Location, state.Graph.ToPlace(zone)))
            .Select(zone => (int?)zone)
            .FirstOrDefault();
        if (goal is { } home)
        {
            Send(ship, home);
        }
    }

    /// <summary>Sends troops that have nothing to do on land to the most promising coast.</summary>
    private void PlanLanding(CountryId country, int index, List<Theater> theaters)
    {
        // Whoever has agreed on a landing keeps its ships for it.
        if (state.Wishes.FindLanding(country) is not null || FindInvaders(country, theaters) is not { } invaders)
        {
            return;
        }

        var (troops, free, idle) = invaders;
        int? tooStrong = null;
        var reachable = state.Seas.ReachOf(index, PortsAround(country, idle.Troops[0].Location));
        var defenders = new Dictionary<int, int>();
        foreach (var target in FindTargets(country, reachable, theaters, idle).ToArray())
        {
            var force = troops
                .OrderBy(division => state.Graph.GetDirectDistance(division.Location, target)).ThenBy(division => division.Id)
                .Take(free).ToList();
            if (state.IsFriendly(country, target))
            {
                var (own, enemies) = CountSides(target);
                force = enemies == 0 ? [] : [.. force.Take((enemies * WantedFrontPercent / 100) + LeastFront - own)];
            }
            else
            {
                if (CountDefenders(target) > force.Count * MostDefendersPerInvader
                    || (combat.DefendersOf(target, force).Count > 0 && !combat.CanWin(force, target, isLanding: true)))
                {
                    tooStrong ??= target;
                    continue;
                }
            }

            var isUnderWay = false;
            foreach (var division in force)
            {
                isUnderWay |= execute(new MoveDivision(country, division.Id, state.GetPlaceId(target))) == CommandResult.Accepted;
            }

            if (isUnderWay)
            {
                return;
            }
        }

        if (tooStrong is { } goal)
        {
            AskForLanding(country, goal);
        }

        // The divisions of both sides around an overseas front, together with those on their way there.
        (int Own, int Enemies) CountSides(int target)
        {
            var distances = state.Graph.GetDistances([(target, 0)], province => state.MayEnter(country, province));
            var (own, enemies) = (0, 0);
            foreach (var division in state.Divisions)
            {
                var place = division.Path.Count > 0 ? division.Path.Last() : division.Location;
                if (division.Type.IsLand && !state.Graph.IsSea(place) && distances[place] < int.MaxValue)
                {
                    own += division.Owner == country || state.IsAllied(country, division.Owner) ? 1 : 0;
                    enemies += state.IsAtWar(country, division.Owner) ? 1 : 0;
                }
            }

            return (own, enemies);
        }

        // Neighbouring targets share the result.
        int CountDefenders(int target)
        {
            if (!defenders.TryGetValue(target, out var count))
            {
                (count, var distances) = CountDefendersAround(country, target);
                for (var province = 0; province < distances.Length; province++)
                {
                    if (distances[province] < int.MaxValue)
                    {
                        defenders[province] = count;
                    }
                }
            }

            return count;
        }
    }

    /// <summary>The troops that a country can spare, how many of them find room on its ships, and the theater where they wait.</summary>
    private (List<Division> Troops, int Free, Theater Idle)? FindInvaders(CountryId country, List<Theater> theaters)
    {
        var free = Math.Min(LargestLanding, state.FreeTransportsOf(country));
        if (free <= 0)
        {
            return null;
        }

        var idle = theaters.Where(theater => !theater.Neighbours.Any(other => state.IsAtWar(country, other)))
            .MaxBy(theater => theater.Troops.Count);
        if (idle is null)
        {
            return null;
        }

        // A part of the whole army always stays, a larger one if there is somebody at the border.
        var army = state.ArmyOf(country).Count(division => division.Type.IsLand);
        var home = Math.Max(
            LeastAtHome,
            army * (idle.Neighbours.Any(other => state.TroopsOf(other).Any()) ? GuardedHomePercent : QuietHomePercent) / 100);
        var spare = idle.Troops.Count - home;
        var troops = idle.Troops
            .Where(IsFit)
            .ToList();
        free = Math.Min(free, Math.Min(spare, troops.Count));
        return free <= 0 ? null : (troops, free, idle);
    }

    /// <summary>Asks the strongest ally with which a landing could succeed that is too difficult alone.</summary>
    private void AskForLanding(CountryId country, int target)
    {
        var enemy = state.World.GetController(target);
        foreach (var ally in state.AlliesOf(country).Where(ally => state.IsAtWar(ally, enemy))
            .OrderByDescending(state.PowerOf).ThenBy(ally => ally).ToArray())
        {
            var wish = new MakeWish(country, ally, WishKind.Landing, state.World.Provinces[target].Id);
            if (WishRules.Check(state, wish, order) == CommandResult.Accepted && JudgeLanding(ally, country, target) is null)
            {
                execute(wish);
                return;
            }
        }
    }

    /// <summary>Why a country would not take part in the landing of an ally, or null if it would.</summary>
    public WishRefusal? JudgeLanding(CountryId country, CountryId leader, int target)
    {
        if (FindInvaders(country, Fronts.FindTheaters(state, country)) is not { } invaders)
        {
            return WishRefusal.NoTroops;
        }

        var reachable = state.Seas.ReachOf(state.World.IndexOf(country), PortsAround(country, invaders.Idle.Troops[0].Location));
        if (!state.Graph.GetSeas(target).Any(zone => (reachable & (1UL << zone)) != 0))
        {
            return WishRefusal.NoTroops;
        }

        // The leader knows itself how many it can spare at home.
        List<Division> all =
        [
            .. invaders.Troops.Take(invaders.Free),
            .. state.TroopsOf(leader).Where(IsFit).Take(Math.Min(LargestLanding, state.FreeTransportsOf(leader))),
        ];
        return CountDefendersAround(country, target).Count > all.Count * MostDefendersPerInvader
            || (combat.DefendersOf(target, all).Count > 0 && !combat.CanWin(all, target, isLanding: true))
                ? WishRefusal.TooDangerous
                : null;
    }

    /// <summary>Sends the troops to a common landing in time, so that they arrive on the agreed day.</summary>
    public void JoinLanding(CountryId country, AllyWish landing)
    {
        var target = state.World.IndexOf(landing.Province!.Value);
        var sent = state.TroopsOf(country).Count(IsComing);
        if (sent >= LargestLanding || FindInvaders(country, Fronts.FindTheaters(state, country)) is not { } invaders)
        {
            return;
        }

        var (troops, free, _) = invaders;
        foreach (var division in troops.Where(division => !IsComing(division))
            .OrderBy(division => state.Graph.GetDirectDistance(division.Location, target)).ThenBy(division => division.Id)
            .Take(Math.Min(free, LargestLanding - sent)).ToArray())
        {
            if (state.EstimateHours(division, target) is { } hours && state.Now.HoursSinceStart + hours + HoursPerDay > landing.Start!.Value.HoursSinceStart)
            {
                execute(new MoveDivision(country, division.Id, state.GetPlaceId(target)));
            }
        }

        bool IsComing(Division division) => division.Path.Count > 0 && division.Path.Last() == target;
    }

    /// <summary>The enemies on the land mass of a province, and the distances there.</summary>
    private (int Count, int[] Distances) CountDefendersAround(CountryId country, int target)
    {
        var enemy = state.World.GetController(target);
        var distances = state.Graph.GetDistances([(target, 0)], province => state.IsFriendly(enemy, province));
        return (
            state.Divisions.Count(division => division.Type.IsLand && !state.Graph.IsSea(division.Location)
                && distances[division.Location] < int.MaxValue && state.IsAtWar(country, division.Owner)),
            distances);
    }

    private static bool IsFit(Division division) =>
        !division.IsRetreating && division.Organisation >= LeastOrganisation && division.Strength >= LeastStrength;

    /// <summary>The sea zones from which enemies without a border can land in a theater, as the bits of a number.</summary>
    public ulong FindThreat(CountryId country, Theater theater)
    {
        var threat = 0UL;
        foreach (var enemy in state.EnemiesOf(country).Except(theater.Neighbours))
        {
            threat |= Fronts.ReachOf(state, enemy, state.Industry[state.World.IndexOf(enemy)].Ports);
        }

        return threat;
    }

    /// <summary>Posts divisions that belong to no army group at the most important coasts, one each.</summary>
    public void GuardCoast(CountryId country, Theater theater, ulong threat)
    {
        var free = theater.Troops.Where(division => division.ArmyGroup is null && !division.IsFighting && !division.IsRetreating).ToList();
        if (threat == 0 || free.Count == 0)
        {
            return;
        }

        var distances = state.Graph.GetDistances([(free[0].Location, 0)], province => state.IsFriendly(country, province));
        var coasts = Enumerable.Range(0, state.World.Provinces.Count)
            .Where(province => distances[province] < int.MaxValue
                && state.World.GetController(province) == country
                && state.Graph.GetSeas(province).Any(zone => (threat & (1UL << zone)) != 0))
            .OrderByDescending(state.World.GetIndustry).ThenBy(province => province)
            .Take(free.Count).ToList();
        foreach (var division in free.ToArray())
        {
            if (coasts.Remove(division.Path.Count > 0 ? division.Path.Last() : division.Location))
            {
                free.Remove(division);
            }
        }

        foreach (var (division, coast) in free.Zip(coasts))
        {
            execute(new MoveDivision(country, division.Id, state.GetPlaceId(coast)));
        }
    }

    /// <summary>The sea zones that troops can reach on foot.</summary>
    private ulong PortsAround(CountryId country, int start)
    {
        var distances = state.Graph.GetDistances([(start, 0)], province => state.IsFriendly(country, province));
        var ports = 0UL;
        for (var province = 0; province < distances.Length; province++)
        {
            foreach (var zone in distances[province] < int.MaxValue ? state.Graph.GetSeas(province) : [])
            {
                ports |= 1UL << zone;
            }
        }

        return ports;
    }

    /// <summary>Coasts worth a landing, the best first: fronts overseas that need help, and coasts of the enemy.</summary>
    private IEnumerable<int> FindTargets(CountryId country, ulong reachable, List<Theater> theaters, Theater idle)
    {
        var home = idle.Troops[0].Location;
        var fronts = Enumerable.Range(0, state.World.Provinces.Count)
            .Where(province => state.IsFriendly(country, province)
                && state.Graph.GetNeighbours(province).Any(link => state.IsAtWar(country, state.World.GetController(link.Province))))
            .Select(province => (province, 0));
        var toFront = state.Graph.GetDistances(fronts, province => state.IsFriendly(country, province));
        var targets = new List<(int Province, int Value)>();
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            if (!state.Graph.GetSeas(province).Any(zone => (reachable & (1UL << zone)) != 0))
            {
                continue;
            }

            var controller = state.World.GetController(province);
            var distance = state.Graph.GetDirectDistance(home, province) / KilometresPerPoint;
            if (state.IsAtWar(country, controller))
            {
                var isCapital = state.World.IndexOf(state.World.GetCountry(controller).CapitalProvince) == province;
                targets.Add((province, (state.World.GetIndustry(province) * FactoryValue) + (isCapital ? CapitalValue : 0) - distance));
            }
            else if (toFront[province] < int.MaxValue)
            {
                var value = theaters.Exists(theater => theater != idle && theater.Troops.Any(division => division.Location == province))
                    ? OwnFrontValue
                    : AlliedFrontValue;
                targets.Add((province, value - distance - (toFront[province] / KilometresPerPoint)));
            }
        }

        // Far coasts without industry are not worth the ships.
        return targets.Where(target => target.Value > 0).OrderByDescending(target => target.Value).ThenBy(target => target.Province).Select(target => target.Province);
    }
}
