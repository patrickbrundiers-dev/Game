using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Trades raw materials once a day at fixed prices. Whoever runs low buys from everyone who has more than he needs.
/// Wars close borders, and the stronger fleet closes the sea to its enemies.
/// </summary>
internal sealed class TradeSystem(GameState state)
{
    /// <summary>A country wants to have this many days of its need in store and sells only what goes beyond.</summary>
    private const int ReserveDays = 60;

    /// <summary>Gaps and surpluses are evened out over this many days.</summary>
    private const int SmoothingDays = 10;

    /// <summary>Between capitals this close, ships stay near the coast, where no foreign fleet stops them.</summary>
    private const int CoastalKilometres = 1000;

    private readonly bool[] _isSeaOpen = new bool[state.World.Countries.Count];

    /// <summary>Trades every good for one day.</summary>
    public void Trade()
    {
        var countries = state.World.Countries.Count;
        for (var country = 0; country < countries; country++)
        {
            var economy = state.Economies[country];
            Array.Clear(economy.Trade);
            economy.Budget = default;
            _isSeaOpen[country] = IsSeaOpen(country);
        }

        // Nobody spends everything on the first good and has nothing left for the others.
        var goods = Enumerable.Range(0, state.Catalog.Goods.Count).Where(good => state.Catalog.Goods[good].Price > 0).ToArray();
        for (var i = 0; i < goods.Length; i++)
        {
            Trade(goods[i], state.Catalog.Goods[goods[i]].Price, goods.Length - i);
        }
    }

    private void Trade(int good, int price, int goodsLeft)
    {
        var (buyers, sellers) = (new List<(int Country, long Amount)>(), new List<(int Country, long Amount)>());
        for (var country = 0; country < state.Economies.Count; country++)
        {
            var economy = state.Economies[country];
            var surplus = economy.Stock[good] - (economy.Usage[good] * ReserveDays);
            if (surplus >= SmoothingDays && economy.MayExport[good])
            {
                sellers.Add((country, surplus / SmoothingDays));
            }
            else if (surplus < 0 && economy.MayImport[good])
            {
                var wanted = Math.Min((-surplus / SmoothingDays) + economy.Usage[good], economy.Money / goodsLeft / price);
                if (wanted > 0)
                {
                    buyers.Add((country, wanted));
                }
            }
        }

        // First everyone spreads the need over all partners, then every seller serves all requests alike.
        var requests = new long[buyers.Count, sellers.Count];
        for (var b = 0; b < buyers.Count; b++)
        {
            var partners = sellers.Select(seller => CanTrade(buyers[b].Country, seller.Country) ? seller.Amount : 0).ToArray();
            var offered = partners.Sum();
            for (var s = 0; s < sellers.Count && offered > 0; s++)
            {
                requests[b, s] = (long)((Int128)buyers[b].Amount * partners[s] / offered);
            }
        }

        for (var s = 0; s < sellers.Count; s++)
        {
            var requested = 0L;
            for (var b = 0; b < buyers.Count; b++)
            {
                requested += requests[b, s];
            }

            for (var b = 0; b < buyers.Count && requested > 0; b++)
            {
                var amount = requested <= sellers[s].Amount
                    ? requests[b, s]
                    : (long)((Int128)requests[b, s] * sellers[s].Amount / requested);
                Exchange(buyers[b].Country, sellers[s].Country, good, amount, price);
            }
        }
    }

    private void Exchange(int buyer, int seller, int good, long amount, int price)
    {
        var (to, from) = (state.Economies[buyer], state.Economies[seller]);
        var cost = amount * price;
        to.Stock[good] += amount;
        to.Trade[good] += amount;
        to.Money -= cost;
        to.Budget = to.Budget with { Imports = to.Budget.Imports + cost };
        from.Stock[good] -= amount;
        from.Trade[good] -= amount;
        from.Money += cost;
        from.Budget = from.Budget with { Exports = from.Budget.Exports + cost };
    }

    private bool CanTrade(int a, int b)
    {
        if (state.Relations.HasWars && (state.Relations.IsAtWar(a, b) || Supports(a, b) || Supports(b, a)))
        {
            return false;
        }

        return state.Industry[a].Neighbours[b]
            || (state.Industry[a].HasCoast && state.Industry[b].HasCoast
                && ((_isSeaOpen[a] && _isSeaOpen[b]) || state.GetCapitalDistance(a, b) <= CoastalKilometres));

        // Nobody sells to the enemies of an ally.
        bool Supports(int friend, int enemy)
        {
            for (var other = 0; other < state.World.Countries.Count; other++)
            {
                if (state.Relations.IsAtWar(other, enemy) && state.Relations.IsAllied(other, friend))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Whether no enemy has a stronger fleet. Allies count on both sides if they take part in the war.</summary>
    private bool IsSeaOpen(int country)
    {
        if (!state.Relations.HasWars)
        {
            return true;
        }

        for (var enemy = 0; enemy < state.World.Countries.Count; enemy++)
        {
            if (state.Relations.IsAtWar(country, enemy) && FleetAgainst(enemy, country) > FleetAgainst(country, enemy))
            {
                return false;
            }
        }

        return true;
    }

    private int FleetAgainst(int country, int enemy)
    {
        var fleet = state.World.Countries[country].Navy;
        for (var ally = 0; ally < state.World.Countries.Count; ally++)
        {
            if (state.Relations.IsAllied(country, ally) && state.Relations.IsAtWar(ally, enemy))
            {
                fleet += state.World.Countries[ally].Navy;
            }
        }

        return fleet;
    }
}
