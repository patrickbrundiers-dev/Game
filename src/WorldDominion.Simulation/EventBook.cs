using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>All events of the scenario, those that wait for a decision, and what became of the others.</summary>
internal sealed class EventBook
{
    private readonly Dictionary<WorldEventId, WorldEventDefinition> _definitions;

    public EventBook(EventRules? rules)
    {
        Rules = rules ?? new EventRules(0, 1, []);
        _definitions = Rules.All.ToDictionary(definition => definition.Id);
        Dated = [.. Rules.All.Where(definition => definition.Trigger == EventTrigger.Date)];
        ByChance = [.. Rules.All.Where(definition => definition.Trigger == EventTrigger.Chance)];
    }

    public EventRules Rules { get; }

    /// <summary>The events that happen at their time.</summary>
    public IReadOnlyList<WorldEventDefinition> Dated { get; }

    /// <summary>The events that chance picks.</summary>
    public IReadOnlyList<WorldEventDefinition> ByChance { get; }

    /// <summary>State of the generator.</summary>
    public long Random { get; set; }

    public SortedDictionary<(CountryId Country, WorldEventId Event), OpenEvent> Open { get; } = [];

    public List<PlannedEvent> Planned { get; } = [];

    public SortedDictionary<(WorldEventId Event, CountryId Country), GameTime> Past { get; } = [];

    public List<TemporaryImprovement> Improvements { get; } = [];

    /// <summary>The news, oldest first.</summary>
    public List<NewsItem> News { get; } = [];

    public WorldEventDefinition Get(WorldEventId id) => _definitions[id];

    public bool Exists(WorldEventId id) => _definitions.ContainsKey(id);

    /// <summary>A number from 0 up to a limit, but never the limit itself. The generator is SplitMix64, whose state is one number.</summary>
    public int Draw(int limit)
    {
        unchecked
        {
            var state = (ulong)Random + 0x9E3779B97F4A7C15;
            Random = (long)state;
            state = (state ^ (state >> 30)) * 0xBF58476D1CE4E5B9;
            state = (state ^ (state >> 27)) * 0x94D049BB133111EB;
            return (int)((state ^ (state >> 31)) % (ulong)limit);
        }
    }

    /// <summary>Picks a number by weight. Weights may be zero, but not all of them.</summary>
    public int DrawByWeight(IReadOnlyList<long> weights)
    {
        // Two draws, because the weights can be numbers of inhabitants.
        var left = (((long)Draw(1 << 30) << 30) | (uint)Draw(1 << 30)) % weights.Sum();
        var i = 0;
        for (; left >= weights[i]; i++)
        {
            left -= weights[i];
        }

        return i;
    }
}
