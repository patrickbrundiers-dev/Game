using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>All treaties, wars and proposals between countries. It only keeps them and knows no consequences.</summary>
internal sealed class Diplomacy(WorldState world)
{
    private readonly SortedDictionary<(CountryId First, CountryId Second, TreatyKind Kind), GameTime?> _treaties = [];
    private readonly SortedDictionary<(CountryId From, CountryId To, OfferKind Kind), DiplomaticOffer> _offers = [];
    private readonly SortedDictionary<(CountryId First, CountryId Second), GameTime> _wars = [];

    private readonly SortedDictionary<(CountryId Country, CountryId To), PeaceDuty> _duties = [];

    // Asked for every step of every search for a way, therefore tables by the numbers of the countries.
    private readonly bool[] _allied = new bool[world.Countries.Count * world.Countries.Count];
    private readonly bool[] _atWar = new bool[world.Countries.Count * world.Countries.Count];

    public IEnumerable<Treaty> Treaties => _treaties.Select(entry =>
        new Treaty(entry.Key.Kind, entry.Key.First, entry.Key.Second, entry.Value));

    public IEnumerable<DiplomaticOffer> Offers => _offers.Values;

    public IEnumerable<War> Wars => _wars.Select(entry => new War(entry.Key.First, entry.Key.Second, entry.Value));

    /// <summary>What defeated countries owe, sorted by country and victor.</summary>
    public IEnumerable<PeaceDuty> Duties => _duties.Values;

    public bool HasWars => _wars.Count > 0;

    public bool IsAtWar(int a, int b) => _atWar[(a * world.Countries.Count) + b];

    /// <summary>Whether two countries are at war with the same third one.</summary>
    public bool HaveCommonEnemy(int a, int b) => HasWars
        && Enumerable.Range(0, world.Countries.Count).Any(other => IsAtWar(a, other) && IsAtWar(b, other));

    public bool IsAllied(int a, int b) => _allied[(a * world.Countries.Count) + b];

    public bool Has(TreatyKind kind, CountryId first, CountryId second) => _treaties.ContainsKey(Key(kind, first, second));

    /// <summary>Whether a country has promised not to attack another one.</summary>
    public bool IsBound(CountryId attacker, CountryId target) =>
        Has(TreatyKind.Alliance, attacker, target)
        || Has(TreatyKind.NonAggression, attacker, target)
        || Has(TreatyKind.Guarantee, attacker, target);

    public GameTime? WarSince(CountryId a, CountryId b) => _wars.TryGetValue(Pair(a, b), out var since) ? since : null;

    /// <returns>False if it exists already.</returns>
    public bool TryAdd(Treaty treaty)
    {
        if (!_treaties.TryAdd(Key(treaty.Kind, treaty.First, treaty.Second), treaty.Until))
        {
            return false;
        }

        if (treaty.Kind == TreatyKind.Alliance)
        {
            Mark(_allied, treaty.First, treaty.Second, true);
        }

        return true;
    }

    public bool Remove(TreatyKind kind, CountryId first, CountryId second)
    {
        if (!_treaties.Remove(Key(kind, first, second)))
        {
            return false;
        }

        if (kind == TreatyKind.Alliance)
        {
            Mark(_allied, first, second, false);
        }

        return true;
    }

    /// <summary>A new war ends every other relation between the two.</summary>
    public void AddWar(CountryId a, CountryId b, GameTime since)
    {
        RemoveAllBetween(a, b);
        _wars.Add(Pair(a, b), since);
        Mark(_atWar, a, b, true);
    }

    public void EndWar(CountryId a, CountryId b)
    {
        RemoveAllBetween(a, b);
        _wars.Remove(Pair(a, b));
        Mark(_atWar, a, b, false);
    }

    /// <summary>Removes a country that no longer exists.</summary>
    public void Forget(CountryId country)
    {
        foreach (var other in world.Countries)
        {
            if (other.Id != country)
            {
                EndWar(country, other.Id);
            }
        }
    }

    public DiplomaticOffer? FindOffer(OfferKind kind, CountryId from, CountryId to) =>
        _offers.TryGetValue((from, to, kind), out var offer) ? offer : null;

    public bool TryAdd(DiplomaticOffer offer) => _offers.TryAdd((offer.From, offer.To, offer.Kind), offer);

    public void Remove(DiplomaticOffer offer) => _offers.Remove((offer.From, offer.To, offer.Kind));

    /// <summary>A new duty replaces an old one between the same two.</summary>
    public void Add(PeaceDuty duty) => _duties[(duty.Country, duty.To)] = duty;

    public void Remove(PeaceDuty duty) => _duties.Remove((duty.Country, duty.To));

    /// <summary>In mutual treaties the order of the partners means nothing, so there is only one of them.</summary>
    public static (CountryId First, CountryId Second) Pair(CountryId a, CountryId b) => a < b ? (a, b) : (b, a);

    /// <summary>Puts the partners of a mutual treaty in their fixed order.</summary>
    public static Treaty Normalize(Treaty treaty)
    {
        var key = Key(treaty.Kind, treaty.First, treaty.Second);
        return treaty with { First = key.First, Second = key.Second };
    }

    private static (CountryId First, CountryId Second, TreatyKind Kind) Key(TreatyKind kind, CountryId first, CountryId second)
    {
        var (a, b) = kind == TreatyKind.Guarantee ? (first, second) : Pair(first, second);
        return (a, b, kind);
    }

    private void RemoveAllBetween(CountryId a, CountryId b)
    {
        _duties.Remove((a, b));
        _duties.Remove((b, a));
        foreach (var kind in Enum.GetValues<TreatyKind>())
        {
            Remove(kind, a, b);
            Remove(kind, b, a);
        }

        foreach (var kind in Enum.GetValues<OfferKind>())
        {
            _offers.Remove((a, b, kind));
            _offers.Remove((b, a, kind));
        }
    }

    private void Mark(bool[] table, CountryId a, CountryId b, bool value)
    {
        var (i, j) = (world.IndexOf(a), world.IndexOf(b));
        table[(i * world.Countries.Count) + j] = value;
        table[(j * world.Countries.Count) + i] = value;
    }
}
