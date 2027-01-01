using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>What allies have asked each other for. It only keeps the wishes and knows no consequences.</summary>
internal sealed class WishBook
{
    private readonly SortedDictionary<(CountryId From, CountryId To, WishKind Kind), AllyWish> _wishes = [];

    /// <summary>All wishes, sorted by the two countries and the kind.</summary>
    public IReadOnlyCollection<AllyWish> All => _wishes.Values;

    public AllyWish? Find(CountryId from, CountryId to, WishKind kind) => _wishes.TryGetValue((from, to, kind), out var wish) ? wish : null;

    /// <summary>Adds a wish or replaces the one of the same kind between the same two.</summary>
    public void Set(AllyWish wish) => _wishes[(wish.From, wish.To, wish.Kind)] = wish;

    public void Remove(AllyWish wish) => _wishes.Remove((wish.From, wish.To, wish.Kind));

    /// <summary>Whether a country has promised arms to another one.</summary>
    public bool HasPromisedArms(CountryId supporter, CountryId recipient) => Find(recipient, supporter, WishKind.Arms) is { State: WishState.Granted };

    /// <summary>The common landing in which a country takes part, if there is one. There is never more than one.</summary>
    public AllyWish? FindLanding(CountryId country)
    {
        foreach (var wish in _wishes.Values)
        {
            if (wish is { Kind: WishKind.Landing, State: WishState.Granted } && (wish.From == country || wish.To == country))
            {
                return wish;
            }
        }

        return null;
    }
}
