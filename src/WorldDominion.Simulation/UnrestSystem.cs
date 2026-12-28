using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Conquered countries become restive under the <see cref="WorldOrder"/>, the faster the more foreign land their occupier rules.
/// Garrisons calm them. In the end they become independent again, with what is left of their homeland in this occupier's hands.
/// The people of colonies want a country of their own as well. That grows as the scenario plans it, faster if their ruler is weak.
/// </summary>
internal sealed class UnrestSystem(GameState state, WorldOrder? order) : ISimulationSystem
{
    private const int HoursPerDay = 24;
    private const int Days = 30;

    /// <summary>Points per month in every occupied country, and one more for so many percent of foreign land.</summary>
    private const int LeastGrowth = 2;
    private const int PercentPerPoint = 10;

    /// <summary>Points that a full garrison removes per month. A smaller one only slows the unrest down.</summary>
    private const int Calming = 3;

    /// <summary>One division for so many thousand inhabitants is a full garrison.</summary>
    private const int PeoplePerDivision = 1500;

    /// <summary>After one country has gone, the occupier makes concessions to the others.</summary>
    private const int Concession = 100;

    /// <summary>When a movement in a colony has grown so far, it demands independence openly.</summary>
    private const int DemandPoints = 600;

    /// <summary>A usual colonial power gives in at this point, and the plan of the scenario is made for it.</summary>
    public const int YieldPoints = 900;

    /// <summary>What changes the growth of a movement, in percent.</summary>
    private const int WeakRulerPercent = 15;
    private const int HarshRulerPercent = -25;
    private const int GarrisonPercent = -50;

    public void Tick(GameTime time)
    {
        if (order is null || time.HoursSinceStart % (Days * HoursPerDay) != 0)
        {
            return;
        }

        for (var country = 0; country < state.Unrest.Length; country++)
        {
            if (state.World.IsColony(country))
            {
                Stir(country, state.World.Colonies[country]!, time);
            }
        }

        // Conquered countries stay quiet until the great wars are over.
        if (time < order.From)
        {
            return;
        }

        state.Memories.Forget(state.Now);
        var board = new RelationBoard(state, order);
        for (var country = 0; country < state.Unrest.Length; country++)
        {
            if (state.World.IsColony(country))
            {
                continue;
            }

            if (state.IsAlive(state.World.Countries[country].Id))
            {
                state.Unrest[country] = 0;
                continue;
            }

            var (occupier, garrison, needed) = GetGarrison(country);
            // Whoever joined another country by a plan of the scenario has no homeland of its own any more.
            if (needed == 0)
            {
                continue;
            }

            var growth = LeastGrowth + (board.GetForeignPercent(occupier) / PercentPerPoint);
            growth -= (growth + Calming) * Math.Min(garrison, needed) / needed;
            growth += SupportRules.GetUnrest(state, country, needed);
            state.Unrest[country] = Math.Clamp(state.Unrest[country] + growth, 0, Unrest.Full);
            if (state.Unrest[country] == Unrest.Full)
            {
                Restore(country, occupier);
            }
        }
    }

    /// <summary>Lets the movement in a colony grow. The world lets no colony go before the great wars are over.</summary>
    private void Stir(int country, ColonyDefinition plan, GameTime time)
    {
        if (time < plan.From)
        {
            return;
        }

        var (ruler, garrison, needed) = GetGarrison(country);
        var index = state.World.IndexOf(ruler);
        var percent = 100
            + (state.Economies[index].Finances.Crisis > 0 ? WeakRulerPercent : 0)
            + (state.EnemiesOf(ruler).Any() ? WeakRulerPercent : 0)
            + (state.Politics[index]?.Form is GovernmentForm.Dictatorship or GovernmentForm.Authoritarian ? HarshRulerPercent : 0)
            + (GarrisonPercent * Math.Min(garrison, needed) / needed);

        // The share of a month is rounded so that the rest is not lost.
        var hours = plan.Until.HoursSinceStart - plan.From.HoursSinceStart;
        var passed = time.HoursSinceStart - plan.From.HoursSinceStart;
        var month = (YieldPoints * passed / hours) - (YieldPoints * Math.Max(0, passed - (Days * HoursPerDay)) / hours);
        var before = state.Unrest[country];
        var most = time < order!.From ? Unrest.Full - 1 : Unrest.Full;
        state.Unrest[country] = (int)Math.Clamp(
            before + (((month * percent) + 99) / 100) + SupportRules.GetUnrest(state, country, needed), before, most);
        if (before < DemandPoints && state.Unrest[country] >= DemandPoints)
        {
            state.Report(new IndependenceDemanded(state.Now, state.World.Countries[country].Id, ruler));
        }

        if (state.Unrest[country] == Unrest.Full)
        {
            Restore(country, ruler);
        }
    }

    /// <summary>All conquered countries and colonies that someone rules, sorted by ID.</summary>
    public IEnumerable<UnrestInfo> Describe()
    {
        for (var country = 0; country < state.Unrest.Length; country++)
        {
            if (!state.IsAlive(state.World.Countries[country].Id) && GetGarrison(country) is (var occupier, var garrison, > 0 and var needed))
            {
                yield return new UnrestInfo(state.World.Countries[country].Id, occupier, state.Unrest[country] * 100 / Unrest.Full, garrison, needed,
                    state.World.IsColony(country));
            }
        }
    }

    /// <summary>Who owns the capital of a conquered country, and how many divisions it has there and would need.</summary>
    private (CountryId Occupier, int Garrison, int Needed) GetGarrison(int country)
    {
        var (occupier, needed) = GetNeeded(state, country);
        return (occupier, state.TroopsOf(occupier).Count(division => state.World.IsHomeOf(division.Location, country)), needed);
    }

    /// <summary>Who owns the capital of a conquered country or a colony, and how many divisions a full garrison has. Without a homeland there it is 0.</summary>
    public static (CountryId Occupier, int Needed) GetNeeded(GameState state, int country)
    {
        var occupier = state.World.GetOwner(state.World.IndexOf(state.World.Countries[country].CapitalProvince));
        var (hasHomeland, people) = (false, 0L);
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            if (state.World.IsHomeOf(province, country) && state.World.GetOwner(province) == occupier)
            {
                hasHomeland = true;
                people += state.World.GetPopulation(province) / 1000 / Catalog.Unit;
            }
        }

        return (occupier, hasHomeland ? 1 + (int)(people / PeoplePerDivision) : 0);
    }

    private void Restore(int country, CountryId occupier)
    {
        var provinces = DependencyRules.FindProvinces(state, country, occupier);

        // Independence begins in the capital. As long as an enemy of the occupier holds it, everything waits.
        if (!provinces.Contains(state.World.IndexOf(state.World.Countries[country].CapitalProvince)))
        {
            return;
        }

        var wasColony = state.World.IsColony(country);
        DependencyRules.Free(state, country, occupier, provinces, isReleased: false);

        // One colony that has freed itself only encourages the others.
        for (var other = 0; other < state.Unrest.Length; other++)
        {
            if (!wasColony && other != country && !state.World.IsColony(other) && !state.IsAlive(state.World.Countries[other].Id)
                && state.World.GetOwner(state.World.IndexOf(state.World.Countries[other].CapitalProvince)) == occupier)
            {
                state.Unrest[other] = Math.Max(0, state.Unrest[other] - Concession);
            }
        }
    }
}
