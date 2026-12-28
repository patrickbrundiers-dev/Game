using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Lets conquered countries exist again.</summary>
internal static class Independence
{
    /// <summary>A country that returns raises one division for so many provinces.</summary>
    private const int ProvincesPerNewDivision = 4;
    private const int MostNewDivisions = 8;

    /// <summary>Both sides keep the peace for so long.</summary>
    public const int PeaceDays = 10 * 365;

    /// <summary>Gives provinces of a ruler to a country that has none. The capital must be among them.</summary>
    /// <param name="state">The state.</param>
    /// <param name="country">The country that returns.</param>
    /// <param name="ruler">Who owns the provinces now.</param>
    /// <param name="teacher">Whose technologies its people know from the time under foreign rule, if there was one.</param>
    /// <param name="provinces">What it gets.</param>
    public static void Restore(GameState state, int country, CountryId ruler, CountryId? teacher, IReadOnlyList<int> provinces)
    {
        var id = state.World.Countries[country].Id;
        ShareStores(state, country, state.World.IndexOf(ruler), provinces);
        foreach (var province in provinces)
        {
            state.SetController(province, id);
            state.SetOwner(province, id);
        }

        if (teacher is { } other)
        {
            LearnFrom(state, state.Research[country], state.Research[state.World.IndexOf(other)]);
        }

        state.Industry.Forget();
        DiplomacyRules.PromisePeace(state, id, ruler, PeaceDays);
        Settlement.Settle(state);
        state.ForgetAllSupply();
        RaiseArmy(state, country, provinces.Count);
        state.Unrest[country] = 0;
    }

    /// <summary>The country takes money and goods with it, according to its share of the occupier's industry.</summary>
    private static void ShareStores(GameState state, int country, int occupier, IReadOnlyList<int> provinces)
    {
        var (from, to) = (state.Economies[occupier], state.Economies[country]);
        var (part, all) = ((long)provinces.Sum(state.World.GetIndustry), Math.Max(1L, state.Industry[occupier].Industry));
        to.Mode = EconomyMode.Rearmament;
        to.ModeSince = null;
        to.Fallen = 0;
        to.LacksFuel = false;
        to.Finances = default;
        var money = Math.Max(0, from.Money) / all * part;
        from.Money -= money;
        to.Money = money;
        for (var good = 0; good < from.Stock.Length; good++)
        {
            var amount = from.Stock[good] / all * part;
            from.Stock[good] -= amount;
            to.Stock[good] = amount;
        }
    }

    /// <summary>Under foreign rule its people learned whatever was usual there.</summary>
    private static void LearnFrom(GameState state, CountryResearch own, CountryResearch occupier)
    {
        for (var technology = 0; technology < state.Catalog.Technologies.All.Count; technology++)
        {
            if (occupier.Knows(technology) && own.IsOpen(technology))
            {
                own.Learn(technology);
            }
        }
    }

    private static void RaiseArmy(GameState state, int country, int provinces)
    {
        var definition = state.World.Countries[country];
        var type = state.Catalog.UnitTypes.Values
            .Where(type => type.IsLand && state.CanRaise(definition.Id, type))
            .OrderByDescending(type => (long)type.Defense * type.Protection * 1_000_000 / state.Catalog.FullWorkOf(state.Catalog.DivisionOf(type.Id)))
            .ThenBy(type => type.Id).FirstOrDefault();
        for (var i = 0; type is not null && i < Math.Clamp(provinces / ProvincesPerNewDivision, 1, MostNewDivisions); i++)
        {
            state.Form(definition.Id, type, state.World.IndexOf(definition.CapitalProvince));
        }
    }
}
