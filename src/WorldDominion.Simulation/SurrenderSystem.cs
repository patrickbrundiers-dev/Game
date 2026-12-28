using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Ends the resistance of countries that have lost too much, and divides their provinces.</summary>
internal sealed class SurrenderSystem(GameState state) : ISimulationSystem
{
    private const int CapitalWeight = 30;
    private const int ProvincesWeight = 100 - CapitalWeight;

    /// <summary>A country gives up when this much is lost.</summary>
    private const int Limit = 60;

    /// <summary>A factory counts as much as this many provinces.</summary>
    private const int FactoryWeight = 10;

    public void Tick(GameTime time)
    {
        // Every surrender can cause the next one, but each removes a country, so this ends.
        while (state.HasNewConquests)
        {
            state.HasNewConquests = false;

            // Troops can stand in an ally's province that falls to somebody they are not at war with.
            Settlement.SendTroopsHome(state);
            foreach (var country in state.Relations.Wars.SelectMany(war => new[] { war.First, war.Second }).Distinct().Order().ToArray())
            {
                if (GetPercent(country) >= 100)
                {
                    Surrender(country);
                }
            }
        }
    }

    /// <summary>How close a country is to giving up, from 0 to 100.</summary>
    public int GetPercent(CountryId country)
    {
        var (total, lost) = (0L, 0L);
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            if (state.World.GetOwner(province) == country)
            {
                var weight = Weight(province);
                total += weight;
                lost += state.World.GetController(province) == country ? 0 : weight;
            }
        }

        if (total == 0 || lost == total)
        {
            return 100;
        }

        var capital = state.World.IndexOf(state.World.GetCountry(country).CapitalProvince);
        var capitalLost = state.World.GetController(capital) != country;
        var shock = state.Nuclear.Forces[state.World.IndexOf(country)].Shock;
        return (int)Math.Min(100, (((ProvincesWeight * lost / total) + (capitalLost ? CapitalWeight : 0)) * 100 / Limit) + shock);
    }

    private int Weight(int province) => 1 + (state.World.GetIndustry(province) * FactoryWeight);

    private void Surrender(CountryId loser)
    {
        var victor = FindVictor(loser);
        var enemies = state.EnemiesOf(loser).ToArray();
        var taken = new List<int>();
        state.Report(new CountrySurrendered(state.Now, loser, victor));
        state.Memories.Add(new Memory(loser, victor, MemoryKind.Conquered, state.Now));
        state.Unrest[state.World.IndexOf(loser)] = 0;
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            var controller = state.World.GetController(province);
            if (state.World.GetOwner(province) == loser)
            {
                var winner = controller == loser ? victor : controller;
                state.SetController(province, winner);
                state.SetOwner(province, winner);
                taken.Add(province);
            }
            else if (controller == loser)
            {
                state.SetController(province, state.World.GetOwner(province));
            }
        }

        DependencyRules.Forget(state, loser);
        state.Relations.Forget(loser);
        state.ForgetAllSupply();
        SeizeStores(loser, victor);
        SupportRules.Forget(state, loser);
        foreach (var division in state.ArmyOf(loser).ToArray())
        {
            state.Remove(division);
        }

        foreach (var group in state.ArmyGroups.Values.ToArray())
        {
            if (group.Owner == loser)
            {
                state.ArmyGroups.Remove(group.Id);
            }
            else if (group.Target == loser)
            {
                (group.Order, group.Target) = (ArmyGroupOrder.None, null);
            }
        }

        Settlement.Settle(state);
        PeaceRules.Open(state, loser, enemies, taken);
        state.HasNewConquests = true;
    }

    /// <summary>Goods and money go to the victor, and everything begun is lost.</summary>
    private void SeizeStores(CountryId loser, CountryId victor)
    {
        var (from, to) = (state.Economies[state.World.IndexOf(loser)], state.Economies[state.World.IndexOf(victor)]);
        for (var good = 0; good < from.Stock.Length; good++)
        {
            to.Stock[good] += from.Stock[good];
        }

        to.Money += from.Money;
        from.Money = 0;

        // Nobody pays the debts of a country that has surrendered.
        from.Finances = default;
        state.Industry.Forget();
        Array.Clear(from.Stock);
        Array.Clear(from.Usage);
        from.Queue.Clear();

        // Nobody gets the warheads. They are hidden, taken apart or blown up before the enemy comes.
        state.Nuclear.Forget(state.World.IndexOf(loser));
        from.Construction.Clear();
    }

    /// <summary>The enemy that holds the most of the country. Equal shares are decided by ID.</summary>
    private CountryId FindVictor(CountryId loser)
    {
        var enemies = state.EnemiesOf(loser).ToArray();
        var shares = new long[enemies.Length];
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            var index = Array.IndexOf(enemies, state.World.GetController(province));
            if (index >= 0 && state.World.GetOwner(province) == loser)
            {
                shares[index] += Weight(province);
            }
        }

        return enemies[Array.IndexOf(shares, shares.Max())];
    }
}
