using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Work and goods that something consists of. It is made in <paramref name="Size"/> equal steps.</summary>
/// <param name="Size">Number of steps.</param>
/// <param name="Work">Work in thousandths of a factory day, without the work in the goods.</param>
/// <param name="Goods">Thousandths of a unit of every good, in the order of the scenario.</param>
internal sealed record Bill(long Size, long Work, long[] Goods);

/// <summary>The goods of the scenario and what divisions and factories are made of. Goods are numbered in their order.</summary>
internal sealed class Catalog
{
    /// <summary>Everything is counted in thousandths.</summary>
    public const int Unit = 1000;

    private readonly Dictionary<GoodId, int> _index;
    private readonly long[] _workPerUnit;
    private readonly Dictionary<UnitTypeId, Bill> _divisions;
    private readonly Dictionary<UnitTypeId, Bill> _replacements;
    private readonly Dictionary<UnitTypeId, long[]> _needs;
    private readonly Bill[] _goods;

    public Catalog(WorldData scenario)
    {
        Goods = scenario.Goods;
        _index = Goods.Select((good, i) => (good.Id, i)).ToDictionary(entry => entry.Id, entry => entry.i);
        Inputs = [.. Goods.Select(good => good.Inputs.Select(input => (_index[input.Good], (long)input.Amount)).ToArray())];
        _workPerUnit = new long[Goods.Count];
        for (var good = 0; good < Goods.Count; good++)
        {
            _workPerUnit[good] = Goods[good].Work + Inputs[good].Sum(input => _workPerUnit[input.Good] * input.Amount);
        }

        UnitTypes = scenario.UnitTypes.ToDictionary(type => type.Id);
        _divisions = scenario.UnitTypes.ToDictionary(type => type.Id, type => ToBill(type.Cost, type.Equipment, null));
        _replacements = scenario.UnitTypes.ToDictionary(
            type => type.Id, type => ToBill(type.Cost, type.Equipment, DivisionCondition.Full));
        _needs = scenario.UnitTypes.ToDictionary(type => type.Id, type => ToAmounts(type.DailyNeeds));
        _goods = [.. Enumerable.Range(0, Goods.Count).Select(good =>
        {
            var bill = new Bill(Unit, Goods[good].Work, new long[Goods.Count]);
            foreach (var (input, amount) in Inputs[good])
            {
                bill.Goods[input] = amount * Unit;
            }

            return bill;
        })];
        Arms = [.. scenario.UnitTypes.SelectMany(type => type.Equipment).Select(entry => _index[entry.Good]).Distinct()
            .Where(good => !Goods[good].IsRaw).OrderBy(WorkOf).ThenBy(good => good)];
        Finance = scenario.Finance;
        Politics = scenario.Politics;
        Technologies = new TechnologyTree(scenario.Technologies);
        Factory = ToBill(scenario.Factory.Cost, scenario.Factory.Materials, null);
        Fortification = scenario.Land?.Fortification is { } fortification ? ToBill(fortification.Cost, fortification.Materials, null) : null;
    }

    public IReadOnlyList<GoodDefinition> Goods { get; }

    /// <summary>What one unit of every good is made of.</summary>
    public (int Good, long Amount)[][] Inputs { get; }

    /// <summary>The manufactured goods that divisions are equipped with, the simplest first.</summary>
    public int[] Arms { get; }

    public IReadOnlyDictionary<UnitTypeId, UnitTypeDefinition> UnitTypes { get; }

    public TechnologyTree Technologies { get; }

    /// <summary>Rules for debts and crises, or null if there are neither.</summary>
    public FinanceRules? Finance { get; }

    /// <summary>Rules for domestic politics, or null if there are none.</summary>
    public PoliticsRules? Politics { get; }

    /// <summary>A new factory, in thousandths of a factory day.</summary>
    public Bill Factory { get; }

    /// <summary>Another level of fortifications in the same steps, or null if there are none.</summary>
    public Bill? Fortification { get; }

    /// <summary>One unit of a manufactured good, in thousandths of it.</summary>
    public Bill BillOf(int good) => _goods[good];

    /// <summary>All work in one unit of a good, down to the raw materials.</summary>
    public long WorkOf(int good) => _workPerUnit[good];

    /// <summary>A new division, in thousandths of a factory day.</summary>
    public Bill DivisionOf(UnitTypeId type) => _divisions[type];

    /// <summary>A new division, in steps of strength.</summary>
    public Bill ReplacementOf(UnitTypeId type) => _replacements[type];

    /// <summary>What a complete division uses up per day.</summary>
    public long[] DailyNeedsOf(UnitTypeId type) => _needs[type];

    /// <summary>All work in something, down to the raw materials.</summary>
    public long FullWorkOf(Bill bill) => bill.Work + bill.Goods.Select((amount, good) => amount * _workPerUnit[good] / Unit).Sum();

    public bool TryGetIndex(GoodId id, out int index) => _index.TryGetValue(id, out index);

    public long[] ToAmounts(IReadOnlyList<GoodAmount> goods)
    {
        var amounts = new long[Goods.Count];
        foreach (var (good, amount) in goods)
        {
            amounts[_index[good]] += (long)amount * Unit;
        }

        return amounts;
    }

    private Bill ToBill(int cost, IReadOnlyList<GoodAmount> goods, long? size) =>
        new(size ?? ((long)cost * Unit), (long)cost * Unit, ToAmounts(goods));
}
