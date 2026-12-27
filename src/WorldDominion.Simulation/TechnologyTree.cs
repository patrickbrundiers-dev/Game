using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>All technologies, numbered in the order of the scenario. Whatever one requires has a smaller number.</summary>
internal sealed class TechnologyTree
{
    private readonly Dictionary<TechnologyId, int> _index;

    public TechnologyTree(IReadOnlyList<TechnologyDefinition> technologies)
    {
        All = technologies;
        _index = technologies.Select((technology, i) => (technology.Id, i)).ToDictionary(entry => entry.Id, entry => entry.i);
        Requires = [.. technologies.Select(technology => technology.Requires.Select(id => _index[id]).ToArray())];
        KnownBy = new int[technologies.Count];
    }

    public IReadOnlyList<TechnologyDefinition> All { get; }

    /// <summary>What every technology requires.</summary>
    public int[][] Requires { get; }

    /// <summary>How many countries know every technology.</summary>
    public int[] KnownBy { get; }

    public bool TryGetIndex(TechnologyId id, out int index) => _index.TryGetValue(id, out index);

    public int IndexOf(TechnologyId id) => _index[id];
}
