using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>What countries remember about each other. Of every kind only the latest event counts.</summary>
internal sealed class MemoryBook(WorldState world)
{
    private const long HoursPerYear = 365 * 24;

    public static readonly MemoryKind[] Kinds = Enum.GetValues<MemoryKind>();

    // Asked very often, therefore a table by the numbers of the countries. In this order the entries are sorted by ID as well.
    private readonly GameTime?[] _entries = new GameTime?[world.Countries.Count * world.Countries.Count * Kinds.Length];

    public IEnumerable<Memory> All
    {
        get
        {
            for (var i = 0; i < _entries.Length; i++)
            {
                if (_entries[i] is { } since)
                {
                    var pair = i / Kinds.Length;
                    yield return new Memory(
                        world.Countries[pair / world.Countries.Count].Id,
                        world.Countries[pair % world.Countries.Count].Id,
                        Kinds[i % Kinds.Length],
                        since);
                }
            }
        }
    }

    /// <summary>How long something is remembered.</summary>
    public static int YearsOf(MemoryKind kind) => kind switch
    {
        MemoryKind.Conquered or MemoryKind.Devastated => 40,
        MemoryKind.Attacked or MemoryKind.Helped or MemoryKind.Fought or MemoryKind.Appalled => 25,
        MemoryKind.Favoured or MemoryKind.Offended or MemoryKind.Meddled => 8,
        _ => 15,
    };

    public void Add(Memory memory) => _entries[IndexOf(world.IndexOf(memory.Holder), world.IndexOf(memory.About), memory.Kind)] = memory.Since;

    /// <summary>When something happened last, by the numbers of the countries.</summary>
    public GameTime? Find(int holder, int about, MemoryKind kind) => _entries[IndexOf(holder, about, kind)];

    /// <summary>How much is left of a memory after some time, from 1000 down to 0.</summary>
    public static long GetFreshness(MemoryKind kind, GameTime since, GameTime now) =>
        Math.Max(0, 1000 - ((now.HoursSinceStart - since.HoursSinceStart) * 1000 / (YearsOf(kind) * HoursPerYear)));

    /// <summary>Removes what is forgotten.</summary>
    public void Forget(GameTime now)
    {
        for (var i = 0; i < _entries.Length; i++)
        {
            if (_entries[i] is { } since && GetFreshness(Kinds[i % Kinds.Length], since, now) == 0)
            {
                _entries[i] = null;
            }
        }
    }

    /// <summary>Whether a country was in a war that began or ended less than this many years ago.</summary>
    public bool IsTiredOfWar(CountryId country, GameTime now, int years)
    {
        var own = world.IndexOf(country);
        for (var other = 0; other < world.Countries.Count; other++)
        {
            if (HaveFought(own, other, now, years))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether two countries, given by their numbers, began or ended a war with each other less than this many years ago.</summary>
    public bool HaveFought(int own, int other, GameTime now, int years)
    {
        foreach (var kind in (ReadOnlySpan<MemoryKind>)[MemoryKind.Attacked, MemoryKind.Conquered, MemoryKind.Fought])
        {
            if (IsFresh(Find(own, other, kind)) || IsFresh(Find(other, own, kind)))
            {
                return true;
            }
        }

        return false;

        bool IsFresh(GameTime? since) => since is { } then && now.HoursSinceStart - then.HoursSinceStart < years * HoursPerYear;
    }

    private int IndexOf(int holder, int about, MemoryKind kind) =>
        (((holder * world.Countries.Count) + about) * Kinds.Length) + (int)kind;
}
