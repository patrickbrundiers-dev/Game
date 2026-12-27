using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Conquered countries become restive under the <see cref="WorldOrder"/>, the faster the more foreign land their occupier rules.
/// Garrisons calm them. In the end they become independent again, with what is left of their homeland in this occupier's hands.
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

    /// <summary>A country that returns raises one division for so many provinces.</summary>
    private const int ProvincesPerNewDivision = 4;
    private const int MostNewDivisions = 8;

    /// <summary>Both sides keep the peace for so long.</summary>
    private const int PeaceDays = 10 * 365;

    public void Tick(GameTime time)
    {
        if (order is null || time < order.From || time.HoursSinceStart % (Days * HoursPerDay) != 0)
        {
            return;
        }

        state.Memories.Forget(state.Now);
        var board = new RelationBoard(state, order);
        for (var country = 0; country < state.Unrest.Length; country++)
        {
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
            state.Unrest[country] = Math.Clamp(state.Unrest[country] + growth, 0, Unrest.Full);
            if (state.Unrest[country] == Unrest.Full)
            {
                Restore(country, occupier);
            }
        }
    }

    /// <summary>All conquered countries that someone rules, sorted by ID.</summary>
    public IEnumerable<UnrestInfo> Describe()
    {
        for (var country = 0; country < state.Unrest.Length; country++)
        {
            if (!state.IsAlive(state.World.Countries[country].Id) && GetGarrison(country) is (var occupier, var garrison, > 0 and var needed))
            {
                yield return new UnrestInfo(state.World.Countries[country].Id, occupier, state.Unrest[country] * 100 / Unrest.Full, garrison, needed);
            }
        }
    }

    /// <summary>Who owns the capital of a conquered country, and how many divisions it has there and would need.</summary>
    private (CountryId Occupier, int Garrison, int Needed) GetGarrison(int country)
    {
        var occupier = state.World.GetOwner(state.World.IndexOf(state.World.Countries[country].CapitalProvince));
        var (hasHomeland, people) = (false, 0L);
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            if (state.World.GetHomeIndex(province) == country && state.World.GetOwner(province) == occupier)
            {
                hasHomeland = true;
                people += state.World.GetPopulation(province) / 1000 / Catalog.Unit;
            }
        }

        return (
            occupier,
            state.TroopsOf(occupier).Count(division => state.World.GetHomeIndex(division.Location) == country),
            hasHomeland ? 1 + (int)(people / PeoplePerDivision) : 0);
    }

    private void Restore(int country, CountryId occupier)
    {
        var id = state.World.Countries[country].Id;
        var provinces = new List<int>();
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            if (state.World.GetHomeIndex(province) == country
                && state.World.GetOwner(province) == occupier && state.World.GetController(province) == occupier)
            {
                provinces.Add(province);
            }
        }

        // Independence begins in the capital. As long as an enemy of the occupier holds it, everything waits.
        if (!provinces.Contains(state.World.IndexOf(state.World.Countries[country].CapitalProvince)))
        {
            return;
        }

        ShareStores(country, state.World.IndexOf(occupier), provinces);
        foreach (var province in provinces)
        {
            state.SetController(province, id);
            state.SetOwner(province, id);
        }

        LearnFrom(state.Research[country], state.Research[state.World.IndexOf(occupier)]);
        state.Industry.Forget();
        state.Memories.Add(new Memory(id, occupier, MemoryKind.Conquered, state.Now));
        DiplomacyRules.PromisePeace(state, id, occupier, PeaceDays);
        Settlement.Settle(state);
        state.ForgetAllSupply();
        RaiseArmy(country, provinces);
        state.Report(new CountryRestored(state.Now, id, occupier));
        for (var other = 0; other < state.Unrest.Length; other++)
        {
            if (other != country && !state.IsAlive(state.World.Countries[other].Id)
                && state.World.GetOwner(state.World.IndexOf(state.World.Countries[other].CapitalProvince)) == occupier)
            {
                state.Unrest[other] = Math.Max(0, state.Unrest[other] - Concession);
            }
        }

        state.Unrest[country] = 0;
    }

    /// <summary>The country takes money and goods with it, according to its share of the occupier's industry.</summary>
    private void ShareStores(int country, int occupier, List<int> provinces)
    {
        var (from, to) = (state.Economies[occupier], state.Economies[country]);
        var (part, all) = ((long)provinces.Sum(state.World.GetIndustry), Math.Max(1L, state.Industry[occupier].Industry));
        to.Mode = EconomyMode.Rearmament;
        to.ModeSince = null;
        to.Fallen = 0;
        to.LacksFuel = false;
        var money = Math.Max(0, from.Money) / all * part;
        from.Money -= money;
        to.Money = money;
        for (var good = 0; good < from.Stock.Length; good++)
        {
            var amount = from.Stock[good] / all * part;
            from.Stock[good] -= amount;
            to.Stock[good] = amount;
        }
    }

    /// <summary>Under foreign rule its people learned whatever was usual there.</summary>
    private void LearnFrom(CountryResearch own, CountryResearch occupier)
    {
        for (var technology = 0; technology < state.Catalog.Technologies.All.Count; technology++)
        {
            if (occupier.Knows(technology) && own.IsOpen(technology))
            {
                own.Learn(technology);
            }
        }
    }

    private void RaiseArmy(int country, List<int> provinces)
    {
        var definition = state.World.Countries[country];
        var type = state.Catalog.UnitTypes.Values
            .Where(type => type.IsLand && state.CanRaise(definition.Id, type))
            .OrderByDescending(type => (long)type.Defense * type.Protection * 1_000_000 / state.Catalog.FullWorkOf(state.Catalog.DivisionOf(type.Id)))
            .ThenBy(type => type.Id).FirstOrDefault();
        for (var i = 0; type is not null && i < Math.Clamp(provinces.Count / ProvincesPerNewDivision, 1, MostNewDivisions); i++)
        {
            state.Form(definition.Id, type, state.World.IndexOf(definition.CapitalProvince));
        }
    }
}
