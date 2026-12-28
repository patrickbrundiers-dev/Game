using System.Globalization;
using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Runs the economy of every country once a day: mines, foreign trade, taxes and pay, then the work of the factories.
/// The army's upkeep comes first, then replacements for losses, then new divisions and factories. Whatever the state
/// does not need works for the population and earns money.
/// </summary>
internal sealed class EconomySystem(GameState state, PopulationSystem population) : ISimulationSystem
{
    /// <summary>Longest queue of divisions or factories.</summary>
    public const int QueueLimit = 20;

    /// <summary>Upkeep for this many days costs as much as a new division.</summary>
    private const int UpkeepDays = 6000;

    /// <summary>Most strength that a division can regain per day.</summary>
    private const int ReplacementPerDay = DivisionCondition.Full * 3 / 100;

    /// <summary>Losses are made up for in about this time.</summary>
    private const int GenerationDays = 20 * 365;

    /// <summary>Days after which the mode can be changed again.</summary>
    public const int ModeDays = 90;

    /// <summary>Money for a soldier per day, in millionths.</summary>
    private const int PayPerSoldier = 10;

    /// <summary>Mines stop when this many days of their yield are in store.</summary>
    private const int StorageDays = 365;

    /// <summary>Manufactured goods for this many days are kept ready.</summary>
    private const int ReadyDays = 60;

    /// <summary>The need for goods is averaged over this many days.</summary>
    private const int UsageDays = 10;

    /// <summary>What money for the people and for science brings follows the money in about this time.</summary>
    private const int LevelDays = 90;

    /// <summary>Stores and treasury at the start.</summary>
    private const int StartDays = 60;
    private const int StartUnitsPerFactory = 10;

    private readonly TradeSystem _trade = new(state);
    private readonly FinanceSystem _finance = new(state);
    private readonly Workshop _workshop = new(state.Catalog);

    /// <summary>Share of the industry that works for the state.</summary>
    public static int StatePercent(EconomyMode mode) => mode switch
    {
        EconomyMode.Peace => 25,
        EconomyMode.Rearmament => 50,
        _ => 80,
    };

    /// <summary>Soldiers per thousand inhabitants that can be called up.</summary>
    private static int SoldiersPerThousand(EconomyMode mode) => mode switch
    {
        EconomyMode.Peace => 15,
        EconomyMode.Rearmament => 30,
        _ => 80,
    };

    public void Tick(GameTime time)
    {
        if (time.HoursSinceStart % 24 != 0)
        {
            return;
        }

        for (var country = 0; country < state.Economies.Count; country++)
        {
            var (stock, extraction) = (state.Economies[country].Stock, state.Industry[country].Extraction);
            for (var good = 0; good < stock.Length; good++)
            {
                stock[good] = Math.Max(stock[good], Math.Min(stock[good] + extraction[good], extraction[good] * StorageDays));
            }
        }

        _trade.Trade();
        for (var country = 0; country < state.Economies.Count; country++)
        {
            RunDay(state.World.Countries[country], country);
        }

        PeaceRules.PayReparations(state);
        SupportRules.SendMoney(state);
        _finance.CloseDay(_trade);
    }

    /// <summary>Fills stores and treasury as they are at the start of the scenario.</summary>
    public static void Begin(GameState state, int country)
    {
        var (economy, industry) = (state.Economies[country], state.Industry[country]);
        economy.Mode = state.World.Countries[country].Economy;
        economy.Money = GetIncome(industry.Output, economy.Mode) * StartDays;
        for (var good = 0; good < economy.Stock.Length; good++)
        {
            if (state.Catalog.Goods[good].IsRaw)
            {
                economy.Stock[good] = (industry.Extraction[good] * StartDays) + ((long)industry.Industry * StartUnitsPerFactory * Catalog.Unit);
            }
        }
    }

    /// <summary>What the factories that work for the population bring the treasury per day.</summary>
    public static long GetIncome(long output, EconomyMode mode) => output * (100 - StatePercent(mode)) / 100;

    /// <summary>Factories, work per day for the state and the part of it that the army's upkeep needs.</summary>
    public (int Industry, long Output, long Upkeep) GetBudget(CountryId country)
    {
        var index = state.World.IndexOf(country);
        var industry = state.Industry[index];
        return (
            industry.Industry,
            industry.Output * StatePercent(state.Economies[index].Mode) / 100,
            state.ArmyOf(country).Sum(division => state.Catalog.FullWorkOf(state.Catalog.DivisionOf(division.Type.Id)) / UpkeepDays));
    }

    /// <summary>Soldiers that can still be called up.</summary>
    public long GetRecruits(CountryId country)
    {
        var index = state.World.IndexOf(country);
        var economy = state.Economies[index];
        var serving = state.ArmyOf(country).Where(division => division.Origin is null).Sum(division => (long)division.Type.Soldiers * division.Strength / DivisionCondition.Full);
        return Math.Max(0, (state.Industry[index].Population * SoldiersPerThousand(economy.Mode)) - serving - economy.Fallen);
    }

    /// <summary>Everything about a country's economy, ready for display.</summary>
    public EconomyInfo Describe(CountryId country)
    {
        var index = state.World.IndexOf(country);
        var (economy, industry) = (state.Economies[index], state.Industry[index]);
        var (_, output, upkeep) = GetBudget(country);
        return new EconomyInfo(
            industry.Industry,
            economy.Mode,
            economy.ModeSince is { } since ? new GameTime(since.HoursSinceStart + (ModeDays * 24)) : GameTime.Start,
            output,
            upkeep,
            economy.ConstructionPercent,
            economy.Money,
            economy.Budget,
            industry.Population,
            population.GetGrowth(country),
            GetRecruits(country),
            economy.LacksFuel,
            economy.Shortage is { } shortage ? state.Catalog.Goods[shortage].Id : null,
            economy.ModernisationPercent,
            state.ArmyOf(country).Count(division => FindSuccessor(state.Research[index], division.Type) is not null),
            new(economy.Spending.Social, ToPercent(economy.Spending.SocialLevel), PopulationSystem.GetSocialGrowth(economy.Spending.SocialLevel)),
            new(economy.Spending.Science, ToPercent(economy.Spending.ScienceLevel), ResearchSystem.GetScienceBonus(economy.Spending.ScienceLevel)),
            [.. economy.Queue],
            [.. economy.Construction],
            [.. state.Catalog.Goods.Select((good, i) => new GoodInfo(
                good, economy.Stock[i], industry.Extraction[i], economy.Usage[i], economy.Trade[i], economy.MayImport[i], economy.MayExport[i]))],
            _finance.Describe(index));
    }

    private static int ToPercent(int level) => (level + (CountryEconomy.FullLevel / 200)) * 100 / CountryEconomy.FullLevel;

    private void RunDay(CountryDefinition country, int index)
    {
        var (economy, output) = (state.Economies[index], state.Industry[index].Output);
        var army = state.ArmyOf(country.Id);
        if (output == 0 && army.Count == 0)
        {
            return;
        }

        // War is the only reason for a war economy.
        if (economy.Mode == EconomyMode.War && !state.EnemiesOf(country.Id).Any())
        {
            economy.Mode = EconomyMode.Rearmament;
            state.Report(new WarEconomyEnded(state.Now, country.Id));
        }

        var work = output * StatePercent(economy.Mode) / 100;
        _workshop.Open(economy.Stock, work);
        Maintain(economy, army, state.EnemiesOf(country.Id).Any());
        var recruits = GetRecruits(country.Id);
        var called = Replace(economy, army, recruits, economy.Queue.Count > 0 ? _workshop.Work / 2 : _workshop.Work);
        recruits -= called;
        if (state.Politics[index] is { } politics)
        {
            politics.NewFallen += called;
        }

        NuclearRules.Work(state, index, _workshop, work);
        SendArms(country.Id, work);
        Modernise(economy, army, state.Research[index], _workshop.Work * economy.ModernisationPercent / 100);

        // Both queues get their share first, and whatever one of them cannot use goes to the other.
        var isPaid = Pay(economy, army);
        var forConstruction = economy.Construction.Count == 0 ? 0 : _workshop.Work * economy.ConstructionPercent / 100;
        if (isPaid)
        {
            Produce(country, economy, ref recruits, _workshop.Work - forConstruction);
        }

        Construct(country, economy, state.Research[index]);
        if (isPaid && forConstruction > 0)
        {
            Produce(country, economy, ref recruits, _workshop.Work);
        }

        FillStores(economy, army);
        var taxes = output - work + _workshop.Work;
        economy.Money += taxes;
        economy.Budget = economy.Budget with { Taxes = taxes };
        Spend(economy, taxes + economy.Budget.Exports, GetPay(army) + _finance.GetDailyInterest(index));
        economy.Shortage = _workshop.Shortage;
        for (var good = 0; good < economy.Usage.Length; good++)
        {
            economy.Usage[good] += (_workshop.Wanted[good] - economy.Usage[good]) / UsageDays;
        }
    }

    /// <summary>Pays for the people and for science, as far as the treasury allows. Both need some months to have an effect.</summary>
    private static void Spend(CountryEconomy economy, long income, long due)
    {
        var (social, science) = (income * economy.Spending.Social / 100, income * economy.Spending.Science / 100);
        var wanted = social + science;

        // The creditors want their interest today, and the soldiers want to be paid tomorrow as well.
        var paid = Math.Min(wanted, Math.Max(0, economy.Money - due));
        var (forSocial, forScience) = wanted == 0 ? (0, 0) : ((long)((Int128)social * paid / wanted), (long)((Int128)science * paid / wanted));
        economy.Money -= forSocial + forScience;
        economy.Budget = economy.Budget with { Social = forSocial, Science = forScience };
        economy.Spending = economy.Spending with
        {
            SocialLevel = Follow(economy.Spending.SocialLevel, forSocial),
            ScienceLevel = Follow(economy.Spending.ScienceLevel, forScience),
        };

        int Follow(int level, long money)
        {
            var goal = income <= 0 ? 0 : (int)Math.Min(CountryEconomy.FullLevel, (long)((Int128)money * CountryEconomy.FullLevel / income));
            return level + ((goal - level) / LevelDays);
        }
    }

    private void Maintain(CountryEconomy economy, IReadOnlyList<Division> army, bool isAtWar)
    {
        if (army.Count == 0)
        {
            economy.LacksFuel = false;
            return;
        }

        var (work, goods, needs) = (0L, new long[economy.Stock.Length], new long[economy.Stock.Length]);
        foreach (var division in army)
        {
            var bill = state.Catalog.DivisionOf(division.Type.Id);
            var daily = state.Catalog.DailyNeedsOf(division.Type.Id);

            // Ships in the harbour burn no oil, and neither do aircraft on the ground.
            var isIdle = division.Path.Count == 0 && (division.Type.IsNaval
                ? state.GetSupply(division) == 100
                : division.Type.IsAir && (division.Mission == AirMission.Rest || !isAtWar));
            work += bill.Work;
            for (var good = 0; good < goods.Length; good++)
            {
                goods[good] += bill.Goods[good];
                needs[good] += isIdle ? 0 : daily[good];
            }
        }

        economy.LacksFuel = !_workshop.Take(needs);
        _workshop.Make(new Bill(UpkeepDays * Catalog.Unit, work, goods), 0, Catalog.Unit, _workshop.Work);
    }

    /// <returns>The soldiers called up.</returns>
    private long Replace(CountryEconomy economy, IReadOnlyList<Division> army, long recruits, long budget)
    {
        var (called, floor) = (0L, _workshop.Work - budget);
        foreach (var division in army)
        {
            if (division.Strength == DivisionCondition.Full || division.IsRetreating || !GetsReplacements(division))
            {
                continue;
            }

            var soldiers = division.Type.Soldiers;
            var gain = Math.Min(ReplacementPerDay, DivisionCondition.Full - division.Strength);
            if (soldiers > 0)
            {
                gain = (int)Math.Min(gain, (recruits - called) * DivisionCondition.Full / soldiers);
            }

            gain = (int)_workshop.Make(state.Catalog.ReplacementOf(division.Type.Id), division.Strength, gain, _workshop.Work - floor);
            division.Strength += gain;
            called += (long)soldiers * gain / DivisionCondition.Full;
        }

        // Whoever is replaced has fallen. Within a generation others grow up.
        economy.Fallen += called - (economy.Fallen / GenerationDays);
        economy.Mourned += called;
        return called;
    }

    /// <summary>The newest type that replaces another one and that a country can raise, or null if there is none.</summary>
    private UnitTypeDefinition? FindSuccessor(CountryResearch research, UnitTypeDefinition type)
    {
        UnitTypeDefinition? newest = null;
        while (type.Successor is { } id && state.Catalog.UnitTypes[id] is var next && research.Knows(next.Requires))
        {
            (type, newest) = (next, next);
        }

        return newest;
    }

    /// <summary>Gives old divisions the equipment of newer types, one after the other. Half of it can be used again.</summary>
    private void Modernise(CountryEconomy economy, IReadOnlyList<Division> army, CountryResearch research, long budget)
    {
        var floor = _workshop.Work - budget;
        UnitTypeDefinition? impossible = null;
        foreach (var division in army)
        {
            if (_workshop.Work <= floor)
            {
                return;
            }

            if (division.Type.Successor is null
                || division.Path.Count > 0 || division.IsFighting || division.Strength < DivisionCondition.Full
                || !GetsReplacements(division)
                || FindSuccessor(research, division.Type) is not { } type
                || type == impossible)
            {
                continue;
            }

            var bill = state.Catalog.DivisionOf(type.Id);
            var needed = bill.Size / 2;
            var done = Math.Min(needed, economy.ModernisationWork);
            var made = _workshop.Make(bill, done, needed - done, _workshop.Work - floor);
            if (made == 0 && done < needed)
            {
                // The raw materials are missing. Perhaps another type gets by without them.
                impossible = type;
                continue;
            }

            done += made;
            economy.ModernisationWork = done;
            if (done < needed)
            {
                return;
            }

            economy.ModernisationWork = 0;
            division.Equip(type);
            state.Report(new DivisionModernised(state.Now, division.Id, type.Id));
        }
    }

    /// <summary>Ships are repaired only in the harbour. Volunteers have to go home for it.</summary>
    private bool GetsReplacements(Division division) => division.Origin is null
        && (state.Graph.IsSea(division.Location) ? state.GetSupply(division) == 100 : state.GetSupply(division) > 0);

    /// <summary>What the soldiers of an army get for a day.</summary>
    public static long GetPay(IReadOnlyList<Division> army) =>
        army.Sum(division => (long)division.Type.Soldiers * division.Strength / DivisionCondition.Full) * PayPerSoldier / 1000;

    /// <returns>Whether the money was enough. Without pay nobody joins new divisions.</returns>
    private static bool Pay(CountryEconomy economy, IReadOnlyList<Division> army)
    {
        var due = GetPay(army);
        var paid = Math.Min(due, economy.Money);
        economy.Money -= paid;
        economy.Budget = economy.Budget with { Pay = paid };
        return paid == due;
    }

    private void Produce(CountryDefinition country, CountryEconomy economy, ref long recruits, long budget)
    {
        var floor = _workshop.Work - budget;
        while (_workshop.Work > floor && economy.Queue.Count > 0)
        {
            var item = economy.Queue[0];
            var type = state.Catalog.UnitTypes[item.Type];
            var bill = state.Catalog.DivisionOf(item.Type);
            if (recruits < type.Soldiers)
            {
                return;
            }

            var progress = item.Progress + _workshop.Make(bill, item.Progress, bill.Size - item.Progress, _workshop.Work - floor);
            if (progress < bill.Size || FindPlace(country, type) is not { } place)
            {
                economy.Queue[0] = item with { Progress = progress };
                return;
            }

            recruits -= type.Soldiers;
            economy.Queue.RemoveAt(0);
            state.Report(new DivisionFormed(state.Now, state.Form(country.Id, type, place).Id, state.GetPlaceId(place)));
        }
    }

    private void Construct(CountryDefinition country, CountryEconomy economy, CountryResearch research)
    {
        while (_workshop.Work > 0 && economy.Construction.Count > 0)
        {
            var item = economy.Construction[0];
            var province = state.World.IndexOf(item.Province);
            var bill = item.IsFortification ? state.FortificationBillOf(research) : state.FactoryBillOf(research);
            if (bill is null || !(item.IsFortification ? state.CanFortify(country.Id, province) : state.CanBuildIn(country.Id, province)))
            {
                economy.Construction.RemoveAt(0);
                continue;
            }

            var progress = item.Progress + _workshop.Make(bill, item.Progress, bill.Size - item.Progress, _workshop.Work);
            if (progress < bill.Size)
            {
                economy.Construction[0] = item with { Progress = progress };
                return;
            }

            economy.Construction.RemoveAt(0);
            if (item.IsFortification)
            {
                var level = state.World.GetFortification(province) + 1;
                state.World.SetFortification(province, level);
                state.Report(new FortificationBuilt(state.Now, item.Province, country.Id, level));
                continue;
            }

            state.SetIndustry(province, state.World.GetIndustry(province) + 1);
            state.Report(new FactoryBuilt(state.Now, item.Province, country.Id));
        }
    }

    /// <summary>
    /// Makes arms for those whom the country supports. They get what their own army uses up most, but no more than they need.
    /// Nobody can see what a movement does with them, so it gets the simplest ones.
    /// </summary>
    private void SendArms(CountryId country, long work)
    {
        foreach (var support in state.Relations.Supports.Where(support => support.Supporter == country && support.ArmsPercent > 0).ToArray())
        {
            var recipient = state.World.IndexOf(support.Recipient);
            var (budget, isCountry) = (work * support.ArmsPercent / 100, state.EnemiesOf(support.Recipient).Any());
            var (economy, army) = (state.Economies[recipient], state.ArmyOf(support.Recipient));
            int[] arms = isCountry ? state.Catalog.Arms : [.. state.Catalog.Arms.Take(1)];
            long[] weights = [.. arms.Select(good => 1 + (economy.Usage[good] * state.Catalog.WorkOf(good) / Catalog.Unit))];
            var sent = 0L;
            for (var i = 0; i < arms.Length; i++)
            {
                var good = arms[i];
                var wanted = isCountry ? (2 * GetReserve(economy, army, good)) - economy.Stock[good] : budget;
                var before = _workshop.Work;
                var made = wanted <= 0 ? 0 : _workshop.Make(state.Catalog.BillOf(good), 0, wanted, budget * weights[i] / weights.Sum());
                sent += before - _workshop.Work;
                if (isCountry)
                {
                    economy.Stock[good] += made;
                }
            }

            state.Relations.Set(support with { Arms = support.Arms + sent });
        }
    }

    /// <summary>A tenth of the army's equipment is a sensible reserve.</summary>
    private long GetReserve(CountryEconomy economy, IReadOnlyList<Division> army, int good) => Math.Max(
        economy.Usage[good] * ReadyDays,
        army.Sum(division => state.Catalog.DivisionOf(division.Type.Id).Goods[good]) / 10);

    /// <summary>Makes manufactured goods in advance, so that losses can be replaced quickly.</summary>
    private void FillStores(CountryEconomy economy, IReadOnlyList<Division> army)
    {
        for (var good = 0; good < economy.Stock.Length; good++)
        {
            if (state.Catalog.Goods[good].IsRaw)
            {
                continue;
            }

            var missing = GetReserve(economy, army, good) - economy.Stock[good];
            if (missing <= 0)
            {
                continue;
            }

            economy.Stock[good] += _workshop.Make(state.Catalog.BillOf(good), 0, missing, _workshop.Work);
        }
    }

    /// <summary>Where a new division appears.</summary>
    private int? FindPlace(CountryDefinition country, UnitTypeDefinition type)
    {
        if (!type.IsNaval)
        {
            return type.IsAir ? state.FindAirfield(country.Id) : state.FindDepot(country);
        }

        return state.FindShipyard(country.Id) is { } shipyard ? state.Graph.ToPlace(state.Graph.GetSeas(shipyard)[0]) : null;
    }
}
