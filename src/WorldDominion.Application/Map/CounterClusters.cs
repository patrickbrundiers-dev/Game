namespace WorldDominion.Application.Map;

/// <summary>Joins counters that would cover each other on the screen, so that a crowded map stays readable.</summary>
public static class CounterClusters
{
    /// <summary>
    /// Goes through the counters in order. Each one joins the first earlier counter of the same kind that it would touch,
    /// otherwise it stays where it is and later ones can join it.
    /// </summary>
    /// <param name="counters">What may be joined with each other, and where it is on the screen.</param>
    /// <param name="width">Counters closer than this touch each other, sideways.</param>
    /// <param name="height">Counters closer than this touch each other, up and down.</param>
    /// <returns>The positions in the list that belong together. The first one of each group gives the place.</returns>
    public static IReadOnlyList<IReadOnlyList<int>> Join<TKind>(
        IReadOnlyList<(TKind Kind, double X, double Y)> counters, double width, double height)
        where TKind : notnull
    {
        ArgumentNullException.ThrowIfNull(counters);
        var groups = new List<List<int>>();
        var byKind = new Dictionary<TKind, List<List<int>>>();
        for (var i = 0; i < counters.Count; i++)
        {
            var (kind, x, y) = counters[i];
            if (!byKind.TryGetValue(kind, out var candidates))
            {
                byKind.Add(kind, candidates = []);
            }

            var near = candidates.Find(group =>
                Math.Abs(counters[group[0]].X - x) < width && Math.Abs(counters[group[0]].Y - y) < height);
            if (near is not null)
            {
                near.Add(i);
                continue;
            }

            candidates.Add([i]);
            groups.Add(candidates[^1]);
        }

        return groups;
    }
}
