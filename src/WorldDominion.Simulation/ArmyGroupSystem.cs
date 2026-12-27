using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Leads the divisions of army groups that have an order. It works for the player and for the computer in the same way.
/// It spreads the divisions along the border with the target, and on the attack it strikes wherever it is stronger.
/// </summary>
internal sealed class ArmyGroupSystem(GameState state, CombatSystem combat) : ISimulationSystem
{
    /// <summary>Every group plans once in this many hours, not all of them in the same hour.</summary>
    private const int WarPlanningHours = 6;
    private const int PeacePlanningHours = 24;

    private const int LeastOrganisation = DivisionCondition.Full * 6 / 10;
    private const int LeastStrength = DivisionCondition.Full * 3 / 10;

    /// <summary>The sector towards the enemy's capital gets this many times more divisions.</summary>
    private const int MainEffortWeight = 3;

    public void Tick(GameTime time)
    {
        foreach (var group in state.ArmyGroups.Values)
        {
            if (group.Order != ArmyGroupOrder.None
                && group.Target is { } target
                && (time.HoursSinceStart + group.Id.Value)
                    % (state.IsAtWar(group.Owner, target) ? WarPlanningHours : PeacePlanningHours) == 0)
            {
                Lead(group, target);
            }
        }
    }

    /// <summary>Provinces of a country that touch provinces held by another one, sorted by number.</summary>
    private List<int> FrontOf(CountryId country, CountryId target)
    {
        var own = state.World.IndexOf(country);
        var front = FrontOf(target, province => state.World.GetControllerIndex(province) == own);

        // Without a border of its own, it fights from the provinces of its allies.
        return front.Count > 0 || !state.IsAtWar(country, target)
            ? front
            : FrontOf(target, province => state.IsFriendly(country, province));
    }

    private List<int> FrontOf(CountryId target, Func<int, bool> isOurs)
    {
        var other = state.World.IndexOf(target);
        var front = new List<int>();
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            if (isOurs(province)
                && state.Graph.GetNeighbours(province).Any(link => state.World.GetControllerIndex(link.Province) == other))
            {
                front.Add(province);
            }
        }

        return front;
    }

    private void Lead(ArmyGroup group, CountryId target)
    {
        var divisions = state.TroopsOf(group.Owner)
            .Where(division => division.ArmyGroup == group.Id && !division.IsRetreating && !state.UsesTransport(division)).ToList();
        var front = FrontOf(group.Owner, target).ToArray();
        if (divisions.Count == 0 || front.Length == 0)
        {
            return;
        }

        var attacks = group.Order == ArmyGroupOrder.Attack && state.IsAtWar(group.Owner, target);
        if (attacks)
        {
            Attack(divisions, front, target);
        }

        Deploy(group.Owner, divisions, front, Weights(front, target, attacks));
    }

    private void Attack(List<Division> divisions, int[] front, CountryId target)
    {
        var ready = divisions.Where(division =>
                division.Path.Count == 0
                && !division.IsFighting
                && division.Organisation >= LeastOrganisation
                && division.Strength >= LeastStrength
                && state.GetSupply(division) > 0)
            .ToLookup(division => division.Location);
        var goals = front.SelectMany(state.Graph.GetNeighbours)
            .Select(link => link.Province)
            .Where(province => state.World.GetController(province) == target)
            .Distinct()
            .Select(province => (Province: province, Defenders: state.DivisionsIn(province).Count(division => division.Type.IsLand && !division.IsRetreating)))
            .OrderBy(goal => goal.Defenders).ThenBy(goal => goal.Province);
        var used = new HashSet<DivisionId>();
        foreach (var (province, defenders) in goals)
        {
            var force = state.Graph.GetNeighbours(province)
                .SelectMany(link => ready[link.Province])
                .Where(division => !used.Contains(division.Id))
                .ToList();
            if (force.Count == 0)
            {
                continue;
            }

            if (defenders == 0)
            {
                // Nobody is there, so the fastest one is enough, unless somebody is on the way already.
                if (divisions.Exists(division => division.Path.TryPeek(out var next) && next == province))
                {
                    continue;
                }

                force = [force.OrderByDescending(division => division.KilometresPerDay).ThenBy(division => division.Id).First()];
            }
            else if (!combat.CanWin(force, province))
            {
                continue;
            }

            foreach (var division in force)
            {
                used.Add(division.Id);
                state.TryOrder(division, province);
            }
        }
    }

    /// <summary>How many divisions each front province should get in relation to the others.</summary>
    private int[] Weights(int[] front, CountryId target, bool attacks)
    {
        var weights = front.Select(province => 2 + state.Graph.GetNeighbours(province)
            .Where(link => state.World.GetController(link.Province) == target)
            .Sum(link => state.DivisionsIn(link.Province).Count(division => division.Type.IsLand))).ToArray();
        if (!attacks)
        {
            return weights;
        }

        var capital = state.World.IndexOf(state.World.GetCountry(target).CapitalProvince);
        var distances = state.Graph.GetDistances([(capital, 0)], _ => true);
        var nearest = front.Min(province => distances[province]);
        for (var i = 0; i < front.Length; i++)
        {
            if (distances[front[i]] == nearest)
            {
                weights[i] *= MainEffortWeight;
            }
        }

        return weights;
    }

    private void Deploy(CountryId owner, List<Division> divisions, int[] front, int[] weights)
    {
        var wanted = Share(divisions.Count, weights);
        var posted = front.ToDictionary(province => province, _ => new List<Division>());
        var free = new List<Division>();
        foreach (var division in divisions)
        {
            // Whoever attacks still belongs to the province where the attack began.
            var target = division.Path.Count > 0 ? division.Path.Last() : division.Location;
            var post = state.IsFriendly(owner, target) ? target : division.Location;
            if (posted.TryGetValue(post, out var there))
            {
                there.Add(division);
            }
            else if (IsFree(division))
            {
                free.Add(division);
            }
        }

        // Small surpluses stay, otherwise the divisions would march to and fro all the time.
        for (var i = 0; i < front.Length; i++)
        {
            var there = posted[front[i]];
            var surplus = there.Count - wanted[i];
            if (surplus > 1 || (surplus > 0 && Enumerable.Range(0, front.Length).Any(j => wanted[j] > 0 && posted[front[j]].Count == 0)))
            {
                free.AddRange(there.Where(IsFree).Take(surplus));
            }
        }

        for (var i = 0; i < front.Length && free.Count > 0; i++)
        {
            var missing = wanted[i] - posted[front[i]].Count;
            if (missing <= 0)
            {
                continue;
            }

            var distances = state.Graph.GetDistances([(front[i], 0)], province => state.IsFriendly(owner, province));
            foreach (var division in free.Where(division => distances[division.Location] < int.MaxValue)
                .OrderBy(division => distances[division.Location]).ThenBy(division => division.Id)
                .Take(missing).ToArray())
            {
                free.Remove(division);
                state.TryOrder(division, front[i], avoidsEnemies: true);
            }
        }
    }

    private bool IsFree(Division division) =>
        !division.IsFighting && (division.Path.Count == 0 || state.IsFriendly(division.Owner, division.Path.Last()));

    /// <summary>
    /// Divides a number in proportion to weights. Everyone gets one first if there is enough, the heaviest otherwise.
    /// </summary>
    internal static int[] Share(int count, int[] weights)
    {
        var shares = new int[weights.Length];
        for (var given = 0; given < count; given++)
        {
            var best = -1;
            for (var i = 0; i < weights.Length; i++)
            {
                if (best < 0 || IsBefore(i, best))
                {
                    best = i;
                }
            }

            shares[best]++;
        }

        return shares;

        bool IsBefore(int a, int b) => (shares[a], shares[b]) switch
        {
            (0, > 0) => true,
            ( > 0, 0) => false,
            _ => (long)weights[a] * ((2 * shares[b]) + 1) > (long)weights[b] * ((2 * shares[a]) + 1),
        };
    }
}
