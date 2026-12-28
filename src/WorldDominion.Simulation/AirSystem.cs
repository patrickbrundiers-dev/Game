using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Lets wings of aircraft fly once a day. Each one looks for the most rewarding target within its range that fits its mission.
/// Fighters follow the attacks of both sides, and the more enemy power meets an attack, the less of it comes through.
/// There is no luck, and nothing of it is saved apart from its results.
/// </summary>
internal sealed class AirSystem(GameState state, CombatSystem combat) : ISimulationSystem
{
    /// <summary>The hour of the day at which all wings attack.</summary>
    private const int AttackHour = 12;

    /// <summary>An attack from the air hurts troops as much as so many hours of fighting on the ground.</summary>
    private const int HoursPerAttack = 10;

    /// <summary>A meeting with enemy aircraft hurts as much as so many hours of fighting.</summary>
    private const int HoursPerMeeting = 12;

    /// <summary>Even against far superior fighters, a part of the attackers gets through.</summary>
    private const int MostInterceptedPercent = 80;

    /// <summary>What an attack costs without any enemy aircraft: guns on the ground, accidents and tired crews.</summary>
    private const int Fatigue = DivisionCondition.Full * 6 / 100;
    private const int Wear = DivisionCondition.Full / 200;

    /// <summary>Below these values wings stay on the ground.</summary>
    private const int LeastOrganisation = DivisionCondition.Full * 4 / 10;
    private const int LeastStrength = DivisionCondition.Full * 3 / 10;

    /// <summary>Below this strength a wing or a division breaks up.</summary>
    private const int LowestStrength = DivisionCondition.Full / 20;

    /// <summary>Power that brings a thousandth of a factory to a standstill.</summary>
    private const int PowerPerDamage = 6000;

    /// <summary>In thousandths. A part of the machines always goes on.</summary>
    private const int MostDamage = 800;
    /// <summary>From this damage on, bombers look for another target.</summary>
    private const int EnoughDamage = 750;
    private const int RepairPerDay = 5;

    /// <summary>The loss of an airfield costs a wing this much strength.</summary>
    private const int EvacuationLoss = DivisionCondition.Full / 5;

    /// <summary>The player hears of damaged factories at every multiple of this value.</summary>
    private const int NewsStep = 250;

    private readonly List<AirRaidInfo> _raids = [];
    private readonly Dictionary<(CountryId, int), int> _sent = [];

    /// <summary>The attacks of the last day.</summary>
    public IReadOnlyList<AirRaidInfo> Raids => _raids;

    public void Tick(GameTime time)
    {
        LeaveLostAirfields();
        if (time.HoursSinceStart % 24 != AttackHour)
        {
            return;
        }

        _raids.Clear();
        Repair();
        if (!state.Relations.HasWars)
        {
            return;
        }

        var ready = state.Wings.Where(IsReady).ToList();
        var attacks = FindAttacks(ready);
        if (attacks.Count == 0)
        {
            return;
        }

        var fighters = ready.Where(wing => wing.Mission == AirMission.Superiority).ToLookup(fighter => FindMeeting(fighter, attacks));
        foreach (var place in attacks.Select(attack => attack.Place).Distinct().Order().ToArray())
        {
            Attack(place, [.. attacks.Where(attack => attack.Place == place).Select(attack => attack.Wing)], [.. fighters[place]]);
        }

        foreach (var division in state.Divisions.Where(division => division.Strength < LowestStrength).ToArray())
        {
            state.Destroy(division);
        }
    }

    /// <summary>Whether an aircraft can attack a place from its airfield. A zone at the coast is always near enough.</summary>
    public bool CanReach(UnitTypeDefinition type, int airfield, int place) =>
        state.Graph.GetDirectDistance(airfield, place) <= type.Range
        || (state.Graph.IsSea(place) && state.Graph.GetSeas(airfield).Contains(state.Graph.ToZone(place)));

    /// <summary>Everything a country could attack in this hour with one of the missions, and how much it is worth.</summary>
    public IEnumerable<(int Place, long Value)> FindTargets(CountryId country, AirMission mission) => mission switch
    {
        AirMission.GroundSupport => combat.Attackers.Keys.Where(place => !state.Graph.IsSea(place))
            .Select(place => (place, EnemiesAt(country, place).Sum(division => division.Power))),
        AirMission.NavalStrike => Enumerable.Range(state.Graph.Provinces, state.Graph.SeaZones)
            .Select(place => (place, EnemiesAt(country, place).Sum(division => division.Power))),
        AirMission.Bombing => Enumerable.Range(0, state.Graph.Provinces)
            .Where(province => state.World.GetDamage(province) < EnoughDamage && state.IsAtWar(country, state.World.GetController(province)))
            .Select(province => (province, (long)state.World.GetIndustry(province))),
        _ => [],
    };

    private bool IsReady(Division wing) =>
        wing.Path.Count == 0 && wing.Mission != AirMission.Rest
        && wing.Organisation >= LeastOrganisation && wing.Strength >= LeastStrength
        && state.GetSupply(wing) > 0;

    /// <summary>The enemies of a country in a sea zone or in the battle for a province.</summary>
    private List<Division> EnemiesAt(CountryId country, int place)
    {
        if (state.Graph.IsSea(place))
        {
            return [.. state.DivisionsIn(place).Where(division => state.IsAtWar(country, division.Owner))];
        }

        return combat.Attackers.TryGetValue(place, out var attackers)
            ? [.. attackers.Concat(combat.DefendersOf(place, attackers)).Where(division => state.IsAtWar(country, division.Owner))]
            : [];
    }

    private List<(Division Wing, int Place)> FindAttacks(List<Division> ready)
    {
        // Several wings of a country share the same list of targets.
        var targets = new Dictionary<(CountryId, AirMission), (int Place, long Value)[]>();
        var attacks = new List<(Division, int)>();
        _sent.Clear();
        foreach (var wing in ready.Where(wing => wing.Mission != AirMission.Superiority))
        {
            var key = (wing.Owner, wing.Mission);
            if (!targets.TryGetValue(key, out var known))
            {
                known = [.. FindTargets(wing.Owner, wing.Mission).Where(target => target.Value > 0)];
                targets.Add(key, known);
            }

            if (Choose(wing, known) is { } place)
            {
                attacks.Add((wing, place));
            }
        }

        return attacks;
    }

    /// <summary>Fighters go where most aircraft of the enemy are, or else where their own side needs protection.</summary>
    private int? FindMeeting(Division fighter, List<(Division Wing, int Place)> attacks) => Choose(
        fighter,
        [.. attacks.GroupBy(attack => attack.Place).OrderBy(group => group.Key).Select(group => (
            group.Key,
            group.Sum(attack => state.IsAtWar(fighter.Owner, attack.Wing.Owner) ? 2L * attack.Wing.Attack
                : IsSameSide(fighter.Owner, attack.Wing.Owner) ? attack.Wing.Attack : 0L)))]);

    /// <summary>The most valuable target within range. Every wing that is on its way already
    /// makes it less valuable, but bombers stay together, because the machines are repaired every day.</summary>
    private int? Choose(Division wing, (int Place, long Value)[] targets)
    {
        (int? best, var most) = (null, 0L);
        foreach (var (place, value) in targets)
        {
            var worth = wing.Mission == AirMission.Bombing ? value : value / (1 + _sent.GetValueOrDefault((wing.Owner, place)));
            if (worth > most && CanReach(wing.Type, wing.Location, place))
            {
                (best, most) = (place, worth);
            }
        }

        if (best is { } chosen)
        {
            _sent[(wing.Owner, chosen)] = _sent.GetValueOrDefault((wing.Owner, chosen)) + 1;
        }

        return best;
    }

    private bool IsSameSide(CountryId a, CountryId b) => a == b || state.IsAllied(a, b);

    private void Attack(int place, Division[] attackers, Division[] fighters)
    {
        Division[] all = [.. attackers.Concat(fighters).OrderBy(wing => wing.Id)];
        var powers = all.ToDictionary(wing => wing, wing => combat.EffectivePower(wing, wing.Defense));
        var success = attackers.ToDictionary(wing => wing, wing =>
        {
            var hostile = all.Where(other => state.IsAtWar(wing.Owner, other.Owner)).Sum(other => powers[other]);
            var own = all.Where(other => IsSameSide(wing.Owner, other.Owner)).Sum(other => powers[other]);
            return (int)(100 - (MostInterceptedPercent * hostile / Math.Max(1, own + hostile)));
        });
        var blows = attackers.ToDictionary(wing => wing, wing => combat.EffectivePower(wing, wing.Attack) * success[wing] / 100);

        foreach (var wing in all)
        {
            Division[] enemies = [.. all.Where(other => state.IsAtWar(wing.Owner, other.Owner))];
            if (enemies.Length > 0)
            {
                CombatSystem.Hurt(enemies, powers[wing] * HoursPerMeeting);
            }
        }

        foreach (var wing in attackers)
        {
            wing.Organisation = Math.Max(0, wing.Organisation - Fatigue);
            wing.Strength = Math.Max(0, wing.Strength - (Wear * 100 / wing.Protection));
        }

        foreach (var group in attackers.GroupBy(wing => (wing.Owner, wing.Mission)).ToArray())
        {
            var power = group.Sum(wing => blows[wing]);
            if (group.Key.Mission == AirMission.Bombing)
            {
                Bomb(place, group.Key.Owner, power);
            }
            else if (EnemiesAt(group.Key.Owner, place) is { Count: > 0 } victims)
            {
                CombatSystem.Hurt(victims, power * HoursPerAttack);
            }
        }

        _raids.AddRange(attackers.GroupBy(wing => (wing.Owner, wing.Location, wing.Mission)).Select(group => new AirRaidInfo(
            group.Key.Owner,
            state.GetPlaceId(group.Key.Location),
            state.GetPlaceId(place),
            group.Key.Mission,
            group.Count(),
            (int)group.Average(wing => success[wing]))));
    }

    private void Bomb(int province, CountryId by, long power)
    {
        var before = state.World.GetDamage(province);
        var damage = (int)Math.Min(MostDamage, before + (power / PowerPerDamage / Math.Max(1, state.World.GetIndustry(province))));
        if (damage == before)
        {
            return;
        }

        state.SetDamage(province, damage);
        if (damage / NewsStep > before / NewsStep)
        {
            state.Report(new FactoriesBombed(state.Now, state.World.Provinces[province].Id, by, damage / 10));
        }
    }

    private void Repair()
    {
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            // Nobody can work in contaminated ruins.
            var least = Math.Min(MostDamage, state.Nuclear.Fallout[province]);
            if (state.World.GetDamage(province) is var damage && damage > least)
            {
                state.SetDamage(province, Math.Max(least, damage - RepairPerDay));
            }
        }
    }

    /// <summary>Wings whose airfield the enemy has taken fly to the nearest one of their side with room, or are lost.</summary>
    private void LeaveLostAirfields()
    {
        foreach (var wing in state.Wings.ToArray())
        {
            if (wing.IsRetreating || state.IsFriendly(wing.Owner, wing.Location))
            {
                continue;
            }

            var refuge = Enumerable.Range(0, state.Graph.Provinces)
                .Where(province => state.IsFriendly(wing.Owner, province)
                    && state.Graph.GetDirectDistance(wing.Location, province) <= 2 * wing.Type.Range)
                .OrderBy(province => state.CountWings(province) >= state.WingsFor(province))
                .ThenBy(province => state.Graph.GetDirectDistance(wing.Location, province)).ThenBy(province => province)
                .Select(province => (int?)province)
                .FirstOrDefault();
            wing.Strength -= EvacuationLoss;
            if (refuge is not { } target || wing.Strength < LowestStrength)
            {
                state.Destroy(wing);
                continue;
            }

            state.FlyTo(wing, target);
            wing.IsRetreating = true;
        }
    }
}
