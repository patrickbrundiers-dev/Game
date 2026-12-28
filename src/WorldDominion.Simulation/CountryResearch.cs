using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>What a country knows and works on. Technologies are numbered as in <see cref="TechnologyTree"/>.</summary>
internal sealed class CountryResearch
{
    private static readonly int FirstYear = GameTime.Start.ToDateTime().Year;
    private static readonly int Kinds = Enum.GetValues<ResearchEffectKind>().Length;
    private static readonly int Classes = Enum.GetValues<UnitClass>().Length;

    private readonly TechnologyTree _tree;
    private readonly bool[] _known;

    /// <summary>Percent of every kind for every class of units. Effects that are not about units stand in the first column.</summary>
    private readonly int[] _percent = [.. Enumerable.Repeat(100, Kinds * Classes)];

    /// <summary>What events add for some time, by the kind.</summary>
    private readonly int[] _temporary = new int[Kinds];

    /// <summary>Even the worst events leave this much.</summary>
    private const int LeastPercent = 20;

    public CountryResearch(TechnologyTree tree, CountryId country)
    {
        _tree = tree;
        _known = new bool[tree.All.Count];
        Progress = new long[tree.All.Count];
        IsOrigin = [.. tree.All.Select(technology => technology.Origins.Any(origin => origin.Country == country))];
        IsAvailable = [.. tree.All.Select((technology, i) => !technology.IsNational || IsOrigin[i])];
        Year = [.. tree.All.Select((technology, i) =>
            IsOrigin[i] ? technology.Origins.First(origin => origin.Country == country).Year : technology.Year)];
        Begin = [.. Year.Select(year => year <= FirstYear ? GameTime.Start : GameTime.FromDateTime(new DateTime(year, 1, 1)))];
    }

    /// <summary>Which technologies the country developed in history.</summary>
    public bool[] IsOrigin { get; }

    /// <summary>Which technologies it can research at all.</summary>
    public bool[] IsAvailable { get; }

    /// <summary>The year in which the time of every technology comes here.</summary>
    public int[] Year { get; }

    /// <summary>The same as an hour. For old technologies it is the first one of the calendar.</summary>
    public GameTime[] Begin { get; }

    public bool IsAutomatic { get; set; } = true;

    public List<int> Queue { get; } = [];

    /// <summary>Thousandths of the cost that are done.</summary>
    public long[] Progress { get; }

    public bool Knows(int technology) => _known[technology];

    public bool Knows(TechnologyId? technology) => technology is not { } id || _known[_tree.IndexOf(id)];

    /// <summary>Whether the country can research a technology and knows everything that it requires.</summary>
    public bool IsOpen(int technology) => IsAvailable[technology] && Array.TrueForAll(_tree.Requires[technology], Knows);

    /// <summary>What an improvable value amounts to, in percent of the value without technologies.</summary>
    public int GetPercent(ResearchEffectKind kind, UnitClass units = default) =>
        Math.Max(LeastPercent, _percent[((int)kind * Classes) + (int)units] + _temporary[(int)kind]);

    /// <summary>Changes a value for some time. The caller has to take it back.</summary>
    public void Adjust(ResearchEffectKind kind, int percent) => _temporary[(int)kind] += percent;

    /// <summary>All improvements by technologies that differ from zero.</summary>
    public IEnumerable<ResearchEffect> GetBonuses()
    {
        foreach (var kind in Enum.GetValues<ResearchEffectKind>())
        {
            foreach (var units in Enum.GetValues<UnitClass>())
            {
                var bonus = _percent[((int)kind * Classes) + (int)units] - 100;
                if (kind > ResearchEffectKind.Speed)
                {
                    if (bonus != 0)
                    {
                        yield return new ResearchEffect(kind, null, bonus);
                    }

                    break;
                }

                if (bonus != 0)
                {
                    yield return new ResearchEffect(kind, units, bonus);
                }
            }
        }
    }

    /// <summary>Adds a technology with its effects. The caller has to draw the consequences.</summary>
    public void Learn(int technology)
    {
        if (_known[technology])
        {
            return;
        }

        _known[technology] = true;
        _tree.KnownBy[technology]++;
        Progress[technology] = 0;
        Queue.Remove(technology);
        foreach (var effect in _tree.All[technology].Effects)
        {
            for (var units = 0; units < Classes; units++)
            {
                if (effect.Units is null || (int)effect.Units == units)
                {
                    _percent[((int)effect.Kind * Classes) + units] += effect.Percent;
                }
            }
        }
    }
}
