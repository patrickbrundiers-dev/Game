using System.Numerics;
using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Which sea zones are closed to a country, because enemy warships are stronger there than those of its side,
/// and which straits.
/// Sets of zones are the bits of a number. The result follows from the fleets and is therefore not saved.
/// </summary>
internal sealed class SeaMap(GameState state)
{
    private readonly int _zones = state.Graph.SeaZones;
    private readonly (int First, int Second, int[] Guards)[] _straits =
    [
        .. state.World.Straits.Select(strait => (
            state.Graph.ToZone(state.IndexOf(strait.First)),
            state.Graph.ToZone(state.IndexOf(strait.Second)),
            strait.Guards.Select(guard => state.World.IndexOf(guard)).ToArray())),
    ];

    /// <summary>Straits closed to the fleets and transports of a country, and those closed even to its trade.</summary>
    private readonly (ulong War, ulong Trade)[] _closedStraits = new (ulong, ulong)[state.World.Countries.Count];

    private readonly ulong[] _blocked = new ulong[state.World.Countries.Count];

    /// <summary>Power of the warships of every country in every zone.</summary>
    private readonly long[] _power = new long[state.World.Countries.Count * state.Graph.SeaZones];

    /// <summary>The zones closed to a country, by its number.</summary>
    public ulong BlockedFor(int country) => _blocked[country];

    /// <summary>Must be called when fleets have moved or fought, or when wars and alliances have changed.</summary>
    /// <param name="onChange">Receives every country whose zones have changed.</param>
    public void Update(Action<int> onChange)
    {
        CountPowers();
        var blocked = new ulong[_blocked.Length];
        var atWar = new bool[_blocked.Length];
        foreach (var war in state.Relations.Wars)
        {
            var (first, second) = (state.World.IndexOf(war.First), state.World.IndexOf(war.Second));
            (atWar[first], atWar[second]) = (true, true);
            for (var zone = 0; zone < _zones; zone++)
            {
                Check(first, second, zone);
                Check(second, first, zone);
            }
        }

        for (var country = 0; country < blocked.Length; country++)
        {
            var straits = atWar[country] ? FindClosedStraits(country) : default;
            if (_blocked[country] != blocked[country] || _closedStraits[country] != straits)
            {
                _blocked[country] = blocked[country];
                _closedStraits[country] = straits;
                onChange(country);
            }
        }

        void Check(int country, int enemy, int zone)
        {
            if (_power[(enemy * _zones) + zone] > 0 && (blocked[country] & (1UL << zone)) == 0)
            {
                var (own, enemies) = Compare(country, zone);
                blocked[country] |= enemies > own ? 1UL << zone : 0;
            }
        }
    }

    /// <summary>Power of the ships on the side of a country and of its enemies in a zone, now.</summary>
    public (long Own, long Enemies) PowersIn(int zone, CountryId country)
    {
        CountPowers();
        return Compare(state.World.IndexOf(country), zone);
    }

    /// <summary>The warships in a zone that can fight, sorted by number.</summary>
    public IEnumerable<Division> ShipsIn(int zone) =>
        state.DivisionsIn(state.Graph.ToPlace(zone)).Where(division => division.Type.IsNaval && !division.IsRetreating);

    /// <summary>All zones that a country can reach from some of them.</summary>
    public ulong ReachOf(int country, ulong starts) => Flood(starts, _blocked[country], _closedStraits[country].War);

    /// <summary>All zones that the merchants of two countries can both reach from some of them.</summary>
    public ulong TradeReachOf(int a, int b, ulong starts) =>
        Flood(starts, _blocked[a] | _blocked[b], _closedStraits[a].Trade | _closedStraits[b].Trade);

    /// <summary>The zones to which a country may go from a zone, as the bits of a number. Fleets there do not matter.</summary>
    public ulong LinksFor(int country, int zone) => LinksWithout(zone, _closedStraits[country].War);

    /// <summary>The straits that a country at war cannot use.</summary>
    private (ulong War, ulong Trade) FindClosedStraits(int country)
    {
        var (war, trade) = (0UL, 0UL);
        for (var i = 0; i < _straits.Length; i++)
        {
            var (isOpen, isHostile) = (false, false);
            foreach (var guard in _straits[i].Guards)
            {
                var holder = state.World.GetControllerIndex(guard);
                isOpen |= holder == country || state.Relations.IsAllied(country, holder);
                isHostile |= state.Relations.IsAtWar(country, holder);
            }

            war |= isOpen ? 0 : 1UL << i;
            trade |= !isOpen && isHostile ? 1UL << i : 0;
        }

        return (war, trade);
    }

    private ulong LinksWithout(int zone, ulong closedStraits)
    {
        var links = state.Graph.GetSeaLinks(zone);
        for (var i = 0; closedStraits >> i != 0 && i < _straits.Length; i++)
        {
            if ((closedStraits & (1UL << i)) != 0)
            {
                var (first, second, _) = _straits[i];
                links &= zone == first ? ~(1UL << second) : zone == second ? ~(1UL << first) : ulong.MaxValue;
            }
        }

        return links;
    }

    private ulong Flood(ulong starts, ulong closed, ulong closedStraits)
    {
        var (reached, open) = (starts & ~closed, starts & ~closed);
        while (open != 0)
        {
            var zone = BitOperations.TrailingZeroCount(open);
            open &= open - 1;
            var next = LinksWithout(zone, closedStraits) & ~closed & ~reached;
            reached |= next;
            open |= next;
        }

        return reached;
    }

    /// <summary>Fighting power of a squadron in its present state.</summary>
    public static long PowerOf(Division ship) => (long)ship.Attack * ship.Strength / DivisionCondition.Full / 100;

    private void CountPowers()
    {
        Array.Clear(_power);
        foreach (var division in state.Divisions)
        {
            if (division.Type.IsNaval && !division.IsRetreating)
            {
                _power[(state.World.IndexOf(division.Owner) * _zones) + state.Graph.ToZone(division.Location)] += PowerOf(division);
            }
        }
    }

    private (long Own, long Enemies) Compare(int country, int zone)
    {
        var (own, enemies) = (0L, 0L);
        for (var other = 0; other < _blocked.Length; other++)
        {
            var power = _power[(other * _zones) + zone];
            if (power == 0)
            {
                continue;
            }

            if (other == country || state.Relations.IsAllied(country, other))
            {
                own += power;
            }
            else if (state.Relations.IsAtWar(country, other))
            {
                enemies += power;
            }
        }

        return (own, enemies);
    }
}
