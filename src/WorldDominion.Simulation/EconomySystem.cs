using System.Globalization;
using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Turns industry into divisions once a day. The army's upkeep comes first, then replacements for losses,
/// then the production queue. Work that nobody needs is lost.
/// </summary>
internal sealed class EconomySystem(GameState state) : ISimulationSystem
{
    /// <summary>Longest production queue.</summary>
    public const int QueueLimit = 20;

    /// <summary>All work is counted in thousandths of a factory day.</summary>
    public const int WorkPerFactory = 1000;

    /// <summary>A factory in an occupied province produces less.</summary>
    private const int OccupiedPercent = 40;

    /// <summary>Upkeep for this many days costs as much as a new division.</summary>
    private const int UpkeepDays = 6000;

    /// <summary>Most strength that a division can regain per day.</summary>
    private const int ReplacementPerDay = DivisionCondition.Full * 3 / 100;

    /// <summary>New divisions are numbered from here, so that they never share a name with those of the scenario.</summary>
    private const int FirstNewNumber = 101;

    public void Tick(GameTime time)
    {
        if (time.HoursSinceStart % 24 != 0)
        {
            return;
        }

        foreach (var country in state.World.Countries)
        {
            var queue = state.Production.GetValueOrDefault(country.Id)?.Queue;
            var army = state.ArmyOf(country.Id);
            if (army.Count > 0 || queue is { Count: > 0 })
            {
                var (_, output, upkeep) = GetBudget(country.Id, army);
                var work = Math.Max(0, output - upkeep);
                work -= Replace(army, queue is { Count: > 0 } ? work / 2 : work);
                if (queue is not null)
                {
                    Produce(country, state.Production[country.Id], work);
                }
            }
        }
    }

    /// <summary>Factories, work per day and upkeep per day.</summary>
    public (int Industry, long Output, long Upkeep) GetBudget(CountryId country, IEnumerable<Division> army)
    {
        var (industry, output) = (0, 0L);
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            var factories = state.World.Provinces[province].Industry;
            if (factories > 0 && state.World.GetController(province) == country)
            {
                industry += factories;
                output += factories * WorkPerFactory * (state.World.GetOwner(province) == country ? 100 : OccupiedPercent) / 100;
            }
        }

        return (industry, output, army.Sum(UpkeepOf));
    }

    public static long UpkeepOf(Division division) => (long)division.Type.Cost * WorkPerFactory / UpkeepDays;

    /// <returns>The work spent.</returns>
    private long Replace(IEnumerable<Division> army, long budget)
    {
        var spent = 0L;
        foreach (var division in army)
        {
            if (division.Strength == DivisionCondition.Full || division.IsRetreating || state.GetSupply(division) == 0)
            {
                continue;
            }

            var fullCost = (long)division.Type.Cost * WorkPerFactory;
            var gain = Math.Min(ReplacementPerDay, DivisionCondition.Full - division.Strength);
            gain = (int)Math.Min(gain, (budget - spent) * DivisionCondition.Full / fullCost);
            division.Strength += gain;
            spent += fullCost * gain / DivisionCondition.Full;
        }

        return spent;
    }

    private void Produce(CountryDefinition country, Production production, long work)
    {
        while (work > 0 && production.Queue.Count > 0)
        {
            var item = production.Queue[0];
            var type = state.UnitTypes[item.Type];
            var missing = ((long)type.Cost * WorkPerFactory) - item.Progress;
            if (work < missing)
            {
                production.Queue[0] = item with { Progress = item.Progress + work };
                return;
            }

            if (FindDepot(country) is not { } depot)
            {
                return;
            }

            work -= missing;
            production.Queue.RemoveAt(0);
            var number = (FirstNewNumber + production.FormedDivisions++).ToString(CultureInfo.InvariantCulture);
            var division = new Division(
                state.NextDivision,
                $"{number}. {type.DivisionName}",
                $"{number}. {type.DivisionShortName}",
                type,
                country.Id,
                depot);
            state.NextDivision = new DivisionId(state.NextDivision.Value + 1);
            state.TryAdd(division);
            state.Report(new DivisionFormed(state.Now, division.Id, state.World.Provinces[depot].Id));
        }
    }

    /// <summary>New divisions appear in the capital or, if it is lost, where most of the remaining industry is.</summary>
    private int? FindDepot(CountryDefinition country)
    {
        var capital = state.World.IndexOf(country.CapitalProvince);
        if (state.World.GetController(capital) == country.Id)
        {
            return capital;
        }

        int? best = null;
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            if (state.World.GetController(province) == country.Id
                && state.World.GetOwner(province) == country.Id
                && (best is null || state.World.Provinces[province].Industry > state.World.Provinces[best.Value].Industry))
            {
                best = province;
            }
        }

        return best;
    }
}
