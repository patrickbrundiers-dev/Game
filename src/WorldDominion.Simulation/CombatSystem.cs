using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Fights all battles, one hour per tick. A battle exists as long as a division wants to march into a province that enemies
/// defend. Troops land from the sea in the same way, but with less force, and warships fight wherever they meet. All this
/// follows from the orders, so battles are not saved. There is no luck: the same situation always ends the same way.
/// </summary>
internal sealed class CombatSystem(GameState state) : ISimulationSystem
{
    /// <summary>Divisions of one side that can fight at once. The others wait as reserve.</summary>
    private const int FrontWidth = 6;

    /// <summary>More room on the front for every further direction of the attack.</summary>
    private const int ExtraWidthPerDirection = 3;

    /// <summary>There is more room at sea.</summary>
    private const int FleetWidth = 20;

    /// <summary>Landing troops fight with this share of their power.</summary>
    private const int LandingPercent = 50;

    /// <summary>Loss of organisation per hour that one point of fighting power causes.</summary>
    private const int LossPerPower = 3;

    /// <summary>An attack causes this many times more loss of organisation than of strength.</summary>
    private const int OrganisationPerStrength = 6;

    /// <summary>Below this organisation a division stops attacking.</summary>
    private const int LeastOrganisationToAttack = DivisionCondition.Full / 5;

    /// <summary>Below this strength a division breaks up.</summary>
    private const int LeastStrength = DivisionCondition.Full / 20;

    private const int LeastSupplyPercent = 25;

    /// <summary>Advantage that makes an attack promising.</summary>
    private const int SafeAdvantagePercent = 115;

    private readonly SortedDictionary<int, List<Division>> _attackers = [];

    /// <summary>Attackers by the place they attack, in the order of the places.</summary>
    public IReadOnlyDictionary<int, List<Division>> Attackers => _attackers;

    public void Tick(GameTime time)
    {
        FindBattles();
        foreach (var (province, attackers) in _attackers)
        {
            // The first battles of this hour can have ended this one.
            attackers.RemoveAll(division => division.IsRetreating || (division.Path.Count == 0 && !division.Type.IsNaval));
            if (attackers.Count > 0)
            {
                Fight(province, attackers);
            }
        }
    }

    /// <summary>Finds all battles and marks everyone who takes part.</summary>
    public void FindBattles()
    {
        _attackers.Clear();
        foreach (var division in state.Divisions)
        {
            division.IsFighting = false;
        }

        if (!state.Relations.HasWars)
        {
            return;
        }

        foreach (var division in state.Divisions)
        {
            if (!division.Type.IsAir && !division.IsRetreating && division.Path.TryPeek(out var next) && state.IsDefended(next, division.Owner))
            {
                if (!_attackers.TryGetValue(next, out var attackers))
                {
                    attackers = [];
                    _attackers.Add(next, attackers);
                }

                attackers.Add(division);
                division.IsFighting = true;
            }
        }

        for (var zone = 0; zone < state.Graph.SeaZones; zone++)
        {
            FindSeaBattle(zone);
        }

        foreach (var (province, attackers) in _attackers)
        {
            foreach (var defender in DefendersOf(province, attackers))
            {
                defender.IsFighting = true;
            }
        }
    }

    /// <summary>The ship with the lowest number that meets an enemy leads the attackers, together with its allies.</summary>
    private void FindSeaBattle(int zone)
    {
        var place = state.Graph.ToPlace(zone);
        if (state.DivisionsIn(place).Count < 2)
        {
            return;
        }

        var ships = state.Seas.ShipsIn(zone).ToList();

        // Many ships belong to few countries, so these are compared and not the ships.
        CountryId[] owners = [.. ships.Select(ship => ship.Owner).Distinct()];
        CountryId[] fighting = [.. owners.Where(owner => Array.Exists(owners, other => state.IsAtWar(owner, other)))];
        if (ships.Find(ship => fighting.Contains(ship.Owner)) is not { } first)
        {
            return;
        }

        fighting = [.. fighting.Where(owner => owner == first.Owner || state.IsAllied(owner, first.Owner))];
        var attackers = ships.FindAll(ship => fighting.Contains(ship.Owner));
        foreach (var ship in attackers)
        {
            ship.IsFighting = true;
        }

        _attackers.Add(place, attackers);
    }

    /// <summary>The divisions that stand against some attackers. Only ships fight at sea.</summary>
    public List<Division> DefendersOf(int province, List<Division> attackers) =>
        [.. state.DivisionsIn(province).Where(division =>
            !division.IsRetreating
            && (state.Graph.IsSea(province) ? division.Type.IsNaval : division.Type.IsLand)
            && attackers.Exists(attacker => state.IsAtWar(attacker.Owner, division.Owner)))];

    /// <summary>Fighting power that counts in a battle. Even troops without supplies fight, but poorly.</summary>
    /// <param name="division">The division.</param>
    /// <param name="power">Its power in hundredths.</param>
    public long EffectivePower(Division division, int power) =>
        (long)power * division.Strength * Math.Max(LeastSupplyPercent, state.GetSupply(division)) / 10_000 / (LacksFuel(division) ? 2 : 1);

    /// <summary>What counts of the power of a division that attacks a place. Land, weather and fortifications take their part.</summary>
    private long AttackOn(int place, Division division)
    {
        var power = EffectivePower(division, division.Attack);
        return state.Graph.IsSea(place)
            ? power
            : power * state.Land.GetAttackPercent(division.Location, place, division.Type.DailyNeeds.Count > 0, state.Now) / 100;
    }

    private long DefenseOf(Division division) => EffectivePower(division, division.Defense);

    /// <summary>Whether a division needs goods every day that its country does not have.</summary>
    public bool LacksFuel(Division division) =>
        division.Type.DailyNeeds.Count > 0 && state.Economies[state.World.IndexOf(division.Owner)].LacksFuel;

    /// <summary>
    /// Whether an attack is promising. Each side loses organisation in proportion to the other side's power on the front,
    /// so the one with the larger product of power and total organisation holds out longer. Reserves count for the latter.
    /// </summary>
    /// <param name="attackers">Who would attack.</param>
    /// <param name="province">The province to attack.</param>
    /// <param name="isLanding">Whether they come from the sea.</param>
    public bool CanWin(List<Division> attackers, int province, bool isLanding = false)
    {
        var defenders = DefendersOf(province, attackers);
        var width = WidthFor(attackers);
        var situation = BattleSituation.Of(false, attackers, defenders.Count);
        var attack = Front(attackers, width).Sum(division => AttackOn(province, division) * (100 + situation.GetAttackBonus(division, attackers)) / 100)
            * (isLanding ? LandingPercent : 100) / 100 / DivisionCondition.Full;
        var defense = Front(defenders, width).Sum(division => DefenseOf(division) * (100 + situation.GetDefenseBonus(division, defenders)) / 100)
            / DivisionCondition.Full;
        return attack * attackers.Sum(Endurance) * 100 >= defense * defenders.Sum(Endurance) * SafeAdvantagePercent;

        static long Endurance(Division division) => (long)division.Organisation * division.Protection / 100;
    }

    /// <summary>How many divisions of each side can fight at once.</summary>
    private static int WidthFor(IEnumerable<Division> attackers) =>
        FrontWidth + (ExtraWidthPerDirection * (attackers.Select(division => division.Location).Distinct().Count() - 1));

    private void Fight(int province, List<Division> attackers)
    {
        var width = state.Graph.IsSea(province) ? FleetWidth : WidthFor(attackers);
        var front = Front(attackers, width);
        var all = DefendersOf(province, attackers);
        if (all.Count == 0)
        {
            return;
        }

        var defenders = Front(all, width);
        var situation = BattleSituation.Of(state.Graph.IsSea(province), attackers, all.Count);
        var attack = front.Sum(division => AttackOn(province, division)
            * (100 + situation.GetAttackBonus(division, attackers)) / 100
            * (state.IsAtSea(division) ? LandingPercent : 100) / 100);
        var defense = defenders.Sum(division => DefenseOf(division) * (100 + situation.GetDefenseBonus(division, all)) / 100);
        Hurt(defenders, attack);
        Hurt(front, defense);
        foreach (var division in defenders)
        {
            if (division.Strength < LeastStrength)
            {
                state.Destroy(division);
            }
            else if (division.Organisation == 0)
            {
                state.Retreat(division);
            }
        }

        foreach (var division in front.Where(division => division.Organisation < LeastOrganisationToAttack || division.Strength < LeastStrength))
        {
            // It may have been beaten as a defender in an earlier battle of this hour.
            if (division.Strength < LeastStrength)
            {
                state.Destroy(division);
            }
            else if (!division.IsRetreating)
            {
                Break(division, province);
            }
        }
    }

    /// <summary>Ends the attack of a tired division. Ships and landing troops cannot stay where they are.</summary>
    private void Break(Division division, int place)
    {
        if (division.Type.IsNaval)
        {
            state.Retreat(division);
            return;
        }

        if (state.IsAtSea(division))
        {
            state.SailHome(division);
        }
        else
        {
            GameState.Stop(division);
        }

        state.Report(new AttackFailed(state.Now, division.Id, state.World.Provinces[place].Id));
    }

    /// <summary>The freshest divisions fight, so that reserves relieve tired ones.</summary>
    private static List<Division> Front(List<Division> divisions, int width) =>
        [.. divisions.OrderByDescending(division => division.Organisation).ThenBy(division => division.Id).Take(width)];

    /// <summary>Takes organisation and strength from divisions that enemy power hits for an hour.</summary>
    /// <param name="divisions">Who is hit. The power is divided equally.</param>
    /// <param name="power">See <see cref="EffectivePower"/>.</param>
    public static void Hurt(IReadOnlyCollection<Division> divisions, long power)
    {
        foreach (var division in divisions)
        {
            var loss = (int)Math.Min(
                DivisionCondition.Full, power * LossPerPower / DivisionCondition.Full / divisions.Count * 100 / division.Protection);
            division.Organisation = Math.Max(0, division.Organisation - loss);
            division.Strength = Math.Max(0, division.Strength - (loss / OrganisationPerStrength));
        }
    }
}
