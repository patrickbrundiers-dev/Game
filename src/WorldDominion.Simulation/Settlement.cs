using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Puts provinces and troops in order after wars and alliances have ended.</summary>
internal static class Settlement
{
    public static void Settle(GameState state)
    {
        ReturnLiberatedProvinces(state);
        SendTroopsHome(state);
    }

    /// <summary>Whoever drove the loser out of a third country's province gives it back.</summary>
    private static void ReturnLiberatedProvinces(GameState state)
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
    public static void SendTroopsHome(GameState state)
    {
        var homes = new Dictionary<(CountryId, int), int?>();
        foreach (var division in state.Divisions.ToArray())
        {
            if (state.MayEnter(division.Owner, division.Location))
            {
                continue;
            }

            // Divisions often stand together, so each search is done once.
            if (!homes.TryGetValue((division.Owner, division.Location), out var home))
            {
                home = FindHome(state, division);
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

    private static int? FindHome(GameState state, Division division)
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
