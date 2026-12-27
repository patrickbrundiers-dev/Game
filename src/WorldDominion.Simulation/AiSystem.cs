using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Leads all countries except the player's. It sees only the state of the world and acts only through commands,
/// so it has no advantage over a player. Its plans follow from the state and are therefore not saved.
/// </summary>
internal sealed class AiSystem(
    GameState state, EconomySystem economy, CountryId player, Func<GameCommand, CommandResult> execute) : ISimulationSystem
{
    private const int HoursPerDay = 24;

    /// <summary>A country thinks about a war once in this many days.</summary>
    private const int WarPlanDays = 90;

    /// <summary>Advantage in percent that a country with aggression 0 would want. Each point of aggression lowers it by one.</summary>
    private const int CautiousAdvantage = 250;

    /// <summary>Upkeep may use up this share of the output in peace and in war.</summary>
    private const int PeaceUpkeepPercent = 50;

    /// <summary>In peace a country without plans for conquest is content with this share of its strongest neighbour's power.</summary>
    private const int DefensivePowerPercent = 150;

    private const int WarUpkeepPercent = 80;

    private const int QueueLength = 2;

    /// <summary>One division in this many is of the strongest type, if the industry can afford it.</summary>
    private const int EliteEvery = 5;
    private const int EliteIndustry = 25;

    /// <summary>A front against an enemy weighs more than a quiet border.</summary>
    private const int WarWeight = 15;

    public void Tick(GameTime time)
    {
        for (var i = (int)(time.HoursSinceStart % HoursPerDay); i < state.World.Countries.Count; i += HoursPerDay)
        {
            var country = state.World.Countries[i];
            if (country.Id != player)
            {
                Lead(country, time, i);
            }
        }
    }

    private void Lead(CountryDefinition country, GameTime time, int index)
    {
        var army = state.ArmyOf(country.Id);
        var enemies = state.EnemiesOf(country.Id).ToArray();
        var budget = economy.GetBudget(country.Id, army);
        if (budget.Industry == 0 && army.Count == 0)
        {
            return;
        }

        var borders = FindBorders(country.Id, _ => true);
        if (enemies.Length > 0 || country.Ai.Aggression > 0 || IsThreatened(country.Id, borders))
        {
            Produce(country.Id, budget, enemies.Length > 0);
        }

        if (army.Count == 0)
        {
            return;
        }


        // An enemy that cannot be reached over land does not stop further plans.
        if (!enemies.Intersect(borders).Any()
            && country.Ai.Aggression > 0
            && time >= country.Ai.ExpansionFrom
            && ((time.HoursSinceStart / HoursPerDay) + index) % WarPlanDays == 0)
        {
            ConsiderWar(country);
        }

        Deploy(country.Id, army, borders);
    }

    private void Produce(CountryId country, (int Industry, long Output, long Upkeep) budget, bool atWar)
    {
        var production = state.Production.GetValueOrDefault(country);
        var limit = budget.Output * (atWar ? WarUpkeepPercent : PeaceUpkeepPercent) / 100;
        if (production is { Queue.Count: >= QueueLength } || budget.Upkeep >= limit)
        {
            return;
        }

        var types = state.UnitTypes.Values.OrderBy(type => type.Cost).ThenBy(type => type.Id).ToArray();
        var number = (production?.FormedDivisions ?? 0) + (production?.Queue.Count ?? 0) + 1;
        var elite = budget.Industry >= EliteIndustry && number % EliteEvery == 0;

        // The usual division is the one that holds best for its price.
        var type = elite ? types[^1] : types.MaxBy(type => type.Defense * 1000 / type.Cost)!;
        execute(new ProduceDivision(country, type.Id));
    }

    private bool IsThreatened(CountryId country, CountryId[] borders) =>
        borders.Length > 0 && state.PowerOf(country) * 100 < borders.Max(state.PowerOf) * DefensivePowerPercent;

    /// <summary>Attacks the richest neighbour that is weak enough. Neighbours of overseas provinces do not count.</summary>
    private void ConsiderWar(CountryDefinition country)
    {
        var mainland = state.Graph.GetDistances(
            [(state.World.IndexOf(country.CapitalProvince), 0)], province => state.World.GetController(province) == country.Id);
        var borders = FindBorders(country.Id, province => mainland[province] < int.MaxValue);
        var own = state.PowerOf(country.Id);
        var victim = borders
            .Where(other => !state.IsAtWar(country.Id, other) && own * 100 >= state.PowerOf(other) * (CautiousAdvantage - country.Ai.Aggression))
            .Select(other => (Country: other, economy.GetBudget(other, []).Industry))
            .OrderByDescending(other => other.Industry).ThenBy(other => other.Country)
            .Select(other => (CountryId?)other.Country)
            .FirstOrDefault();
        if (victim is { } target)
        {
            execute(new DeclareWar(country.Id, target));
        }
    }

    /// <summary>Keeps one army group on every border that needs troops.</summary>
    private void Deploy(CountryId country, IReadOnlyList<Division> army, CountryId[] borders)
    {
        var fronts = borders.Where(other => state.ArmyOf(other).Count > 0 || state.IsAtWar(country, other)).ToArray();
        var groups = state.ArmyGroups.Values.Where(group => group.Owner == country).ToList();
        foreach (var group in groups.Where(group => group.Target is not { } target || !fronts.Contains(target)).ToArray())
        {
            groups.Remove(group);
            execute(new AssignToArmyGroup(
                country, null, [.. army.Where(division => division.ArmyGroup == group.Id).Select(division => division.Id)]));
        }

        if (fronts.Length == 0)
        {
            return;
        }

        var wanted = ArmyGroupSystem.Share(army.Count, [.. fronts.Select(other =>
            (state.ArmyOf(other).Count + 2) * (state.IsAtWar(country, other) ? WarWeight : 1))]);
        var members = army.ToLookup(division => division.ArmyGroup);
        var free = members[null].ToList();
        var missing = new List<(CountryId Front, int Count)>();
        for (var i = 0; i < fronts.Length; i++)
        {
            var there = groups.Find(group => group.Target == fronts[i]) is { } group ? members[group.Id].ToList() : [];

            // Only clear surpluses are moved, otherwise the divisions would travel between the fronts all the time.
            var surplus = there.Count - wanted[i];
            if (surplus > Math.Max(1, wanted[i] / 4))
            {
                free.AddRange(there.Where(division => !division.IsFighting && !division.IsRetreating).Take(surplus));
            }
            else if (surplus < 0)
            {
                missing.Add((fronts[i], -surplus));
            }
        }

        foreach (var (front, count) in missing.OrderByDescending(front => front.Count).ThenBy(front => front.Front))
        {
            var chosen = free.Take(count).ToArray();
            free.RemoveRange(0, chosen.Length);
            if (chosen.Length > 0)
            {
                Send(country, chosen, front);
            }
        }

        foreach (var group in state.ArmyGroups.Values.Where(group => group.Owner == country).ToArray())
        {
            if (group.Target is { } target)
            {
                var order = state.IsAtWar(country, target) ? ArmyGroupOrder.Attack : ArmyGroupOrder.Hold;
                if (group.Order != order)
                {
                    execute(new SetArmyGroupOrder(country, group.Id, order, target));
                }
            }
        }
    }

    private void Send(CountryId country, Division[] divisions, CountryId front)
    {
        DivisionId[] ids = [.. divisions.Select(division => division.Id)];
        var group = state.ArmyGroups.Values.FirstOrDefault(group => group.Owner == country && group.Target == front);
        if (group is not null)
        {
            execute(new AssignToArmyGroup(country, group.Id, ids));
            return;
        }

        var id = state.NextArmyGroup;
        execute(new CreateArmyGroup(country, ids));
        execute(new SetArmyGroupOrder(country, id, ArmyGroupOrder.Hold, front));
    }

    /// <summary>Every country whose provinces touch the chosen provinces of this one, sorted by ID.</summary>
    private CountryId[] FindBorders(CountryId country, Func<int, bool> filter)
    {
        var own = state.World.IndexOf(country);
        var touched = new bool[state.World.Countries.Count];
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            if (state.World.GetControllerIndex(province) == own && filter(province))
            {
                foreach (var link in state.Graph.GetNeighbours(province))
                {
                    touched[state.World.GetControllerIndex(link.Province)] = true;
                }
            }
        }

        touched[own] = false;
        return [.. state.World.Countries.Where((_, i) => touched[i]).Select(other => other.Id)];
    }
}
