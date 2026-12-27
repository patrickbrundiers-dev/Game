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
            foreach (var country in state.Wars.SelectMany(war => new[] { war.First, war.Second }).Distinct().Order().ToArray())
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
        return (int)Math.Min(100, ((ProvincesWeight * lost / total) + (capitalLost ? CapitalWeight : 0)) * 100 / Limit);
    }

    private int Weight(int province) => 1 + (state.World.Provinces[province].Industry * FactoryWeight);

    private void Surrender(CountryId loser)
    {
        var victor = FindVictor(loser);
        state.Report(new CountrySurrendered(state.Now, loser, victor));
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            var controller = state.World.GetController(province);
            if (state.World.GetOwner(province) == loser)
            {
                var winner = controller == loser ? victor : controller;
                state.SetController(province, winner);
                state.SetOwner(province, winner);
            }
            else if (controller == loser)
            {
                state.SetController(province, state.World.GetOwner(province));
            }
        }

        state.EndWars(loser);
        state.Production.Remove(loser);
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

        ReturnLiberatedProvinces();
        SendTroopsHome();
        state.HasNewConquests = true;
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

    /// <summary>Whoever drove the loser out of a third country's province gives it back.</summary>
    private void ReturnLiberatedProvinces()
    {
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            var (owner, controller) = (state.World.GetOwner(province), state.World.GetController(province));
            if (owner != controller && !state.IsAtWar(owner, controller))
            {
                state.SetController(province, owner);
            }
        }
    }

    /// <summary>Troops in provinces that are closed to them now return to the nearest province of their country.</summary>
    private void SendTroopsHome()
    {
        var homes = new Dictionary<(CountryId, int), int?>();
        foreach (var division in state.Divisions.ToArray())
        {
            if (state.World.GetController(division.Location) == division.Owner)
            {
                continue;
            }

            // Divisions often stand together, so each search is done once.
            if (!homes.TryGetValue((division.Owner, division.Location), out var home))
            {
                home = FindHome(division);
                homes.Add((division.Owner, division.Location), home);
            }

            GameState.Stop(division);
            if (home is { } target)
            {
                state.Relocate(division, target);
            }
            else
            {
                state.Destroy(division);
            }
        }
    }

    private int? FindHome(Division division)
    {
        var distances = state.Graph.GetDistances([(division.Location, 0)], _ => true);
        int? home = null;
        for (var province = 0; province < distances.Length; province++)
        {
            if (state.World.GetController(province) == division.Owner
                && (home is null || distances[province] < distances[home.Value]))
            {
                home = province;
            }
        }

        return home;
    }
}
