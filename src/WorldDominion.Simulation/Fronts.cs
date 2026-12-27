using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Divisions that can reach each other over land, and the countries they could fight there.</summary>
/// <param name="Troops">The divisions, sorted by number.</param>
/// <param name="Neighbours">
/// Neighbours of its own provinces and enemies at the borders of its allies there, sorted by ID. Allies are left out.
/// </param>
internal sealed record Theater(IReadOnlyList<Division> Troops, CountryId[] Neighbours);

/// <summary>Finds out where a country can fight. Troops on ships belong to no theater until they are ashore.</summary>
internal static class Fronts
{
    /// <summary>Divides the divisions of a country into those that are connected through its own or allied provinces.</summary>
    public static List<Theater> FindTheaters(GameState state, CountryId country)
    {
        var theaters = new List<Theater>();
        IReadOnlyList<Division> rest = [.. state.TroopsOf(country).Where(division => !state.UsesTransport(division))];
        while (rest.Count > 0)
        {
            var distances = DistancesFrom(state, country, rest[0].Location);
            theaters.Add(new Theater(
                [.. rest.Where(division => distances[division.Location] < int.MaxValue)], FindNeighbours(state, country, distances)));
            rest = [.. rest.Where(division => distances[division.Location] == int.MaxValue)];
        }

        return theaters;
    }

    /// <summary>Whether troops of a country can get to a border or a coast of another one.</summary>
    public static bool CanReach(GameState state, CountryId country, CountryId enemy) =>
        CanLand(state, country, enemy) || FindTheaters(state, country).Exists(theater => theater.Neighbours.Contains(enemy));

    /// <summary>Whether no enemy fleet closes the way over sea from one country to another.</summary>
    public static bool CanLand(GameState state, CountryId country, CountryId target)
    {
        var own = state.World.IndexOf(country);
        return (ReachOf(state, country, state.Industry[own].Ports) & state.Industry[state.World.IndexOf(target)].Ports) != 0;
    }

    /// <summary>The sea zones that a country can reach from some of them without meeting a stronger enemy fleet.</summary>
    public static ulong ReachOf(GameState state, CountryId country, ulong ports) =>
        state.Seas.ReachOf(state.World.IndexOf(country), ports);

    /// <summary>The neighbours of the area around the capital. See <see cref="Theater.Neighbours"/>.</summary>
    public static CountryId[] FindNeighboursOfMainland(GameState state, CountryDefinition country) =>
        FindNeighbours(state, country.Id, DistancesFrom(state, country.Id, state.World.IndexOf(country.CapitalProvince)));

    private static int[] DistancesFrom(GameState state, CountryId country, int start) =>
        state.Graph.GetDistances([(start, 0)], province => state.IsFriendly(country, province));

    private static CountryId[] FindNeighbours(GameState state, CountryId country, int[] distances)
    {
        var own = state.World.IndexOf(country);
        var touched = new bool[state.World.Countries.Count];
        for (var province = 0; province < distances.Length; province++)
        {
            if (distances[province] < int.MaxValue)
            {
                foreach (var link in state.Graph.GetNeighbours(province))
                {
                    // In peace, allies guard their borders themselves.
                    var other = state.World.GetControllerIndex(link.Province);
                    touched[other] |= state.Relations.IsAtWar(own, other)
                        || (state.World.GetControllerIndex(province) == own && !state.IsFriendly(country, link.Province));
                }
            }
        }

        return [.. state.World.Countries.Where((_, i) => touched[i]).Select(other => other.Id)];
    }
}
