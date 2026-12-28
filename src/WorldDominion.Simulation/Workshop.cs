namespace WorldDominion.Simulation;

/// <summary>
/// The factories of one country on one day. Whatever is missing in the stores is made on the way: tanks need vehicles,
/// vehicles need steel and steel needs iron. Only raw materials cannot be made.
/// </summary>
internal sealed class Workshop(Catalog catalog)
{
    private readonly long[] _need = new long[catalog.Goods.Count];
    private readonly long[] _made = new long[catalog.Goods.Count];
    private long[] _stock = [];

    /// <summary>Work that is left today, in thousandths of a factory day.</summary>
    public long Work { get; private set; }

    /// <summary>How much of every good was used today or would have been, had there been enough raw materials.</summary>
    public long[] Wanted { get; } = new long[catalog.Goods.Count];

    /// <summary>The first raw material that ran out today.</summary>
    public int? Shortage { get; private set; }

    /// <summary>Begins a day.</summary>
    /// <param name="stock">The stores of the country. They change with everything that is made.</param>
    /// <param name="work">Work for this day.</param>
    public void Open(long[] stock, long work)
    {
        (_stock, Work, Shortage) = (stock, work, null);
        Array.Clear(Wanted);
    }

    /// <summary>Goes on with something as far as work and materials allow.</summary>
    /// <param name="bill">What it consists of.</param>
    /// <param name="done">Steps that are done already.</param>
    /// <param name="steps">Steps that are wanted now.</param>
    /// <param name="budget">Most work that may be spent.</param>
    /// <returns>The steps made.</returns>
    public long Make(Bill bill, long done, long steps, long budget)
    {
        budget = Math.Min(budget, Work);
        var made = FindMost(bill, done, steps, budget, ignoresRaw: false);
        if (made > 0)
        {
            Work -= Plan(bill, done, made, budget, ignoresRaw: false)!.Value;
            for (var good = 0; good < _need.Length; good++)
            {
                _stock[good] += _made[good] - _need[good];
                Wanted[good] += _need[good];
            }
        }

        // The need for imports is seen once a day, otherwise idle factories would ask for everything at the same time.
        if (made < steps && Shortage is null && FindMissing(bill, done + made, budget) is { } missing)
        {
            Shortage = missing;
            var rest = FindMost(bill, done + made, steps - made, Math.Min(budget, Work), ignoresRaw: true);
            if (Plan(bill, done + made, rest, Work, ignoresRaw: true) is not null)
            {
                for (var good = 0; good < _need.Length; good++)
                {
                    Wanted[good] += _need[good];
                }
            }
        }

        return made;
    }

    /// <summary>Uses up work for something that needs no goods, as far as there is some left.</summary>
    /// <returns>The work spent.</returns>
    public long Spend(long work)
    {
        var spent = Math.Clamp(work, 0, Work);
        Work -= spent;
        return spent;
    }

    /// <summary>Uses up goods from the stores without making them.</summary>
    /// <returns>Whether there was enough.</returns>
    public bool Take(long[] amounts)
    {
        var isEnough = true;
        for (var good = 0; good < amounts.Length; good++)
        {
            Wanted[good] += amounts[good];
            isEnough &= _stock[good] >= amounts[good];
            _stock[good] = Math.Max(0, _stock[good] - amounts[good]);
        }

        return isEnough;
    }

    /// <summary>The largest number of steps that is possible. More steps never need less, so halving the range finds it.</summary>
    private long FindMost(Bill bill, long done, long steps, long budget, bool ignoresRaw)
    {
        if (steps <= 0 || Plan(bill, done, steps, budget, ignoresRaw) is not null)
        {
            return Math.Max(0, steps);
        }

        var (possible, impossible) = (0L, steps);
        while (impossible - possible > 1)
        {
            var middle = (possible + impossible) / 2;
            if (Plan(bill, done, middle, budget, ignoresRaw) is not null)
            {
                possible = middle;
            }
            else
            {
                impossible = middle;
            }
        }

        return possible;
    }

    /// <summary>The raw material that prevents the next step, or null if there is only too little work.</summary>
    private int? FindMissing(Bill bill, long done, long budget)
    {
        if (Plan(bill, done, 1, Math.Min(budget, Work), ignoresRaw: true) is null)
        {
            return null;
        }

        for (var good = 0; good < _need.Length; good++)
        {
            if (catalog.Goods[good].IsRaw && _need[good] > _stock[good])
            {
                return good;
            }
        }

        return null;
    }

    /// <summary>Finds out what some steps need. Goods come after their inputs, so one pass from the end is enough.</summary>
    /// <returns>The work, or null if work or raw materials do not suffice.</returns>
    private long? Plan(Bill bill, long done, long steps, long budget, bool ignoresRaw)
    {
        // The difference of totals leaves no remainder behind, however small the steps are.
        var work = Part(bill.Work);
        for (var good = 0; good < _need.Length; good++)
        {
            _need[good] = Part(bill.Goods[good]);
        }

        for (var good = _need.Length - 1; good >= 0; good--)
        {
            var missing = Math.Max(0, _need[good] - _stock[good]);
            _made[good] = 0;
            if (missing == 0)
            {
                continue;
            }

            if (catalog.Goods[good].IsRaw)
            {
                if (!ignoresRaw)
                {
                    return null;
                }

                continue;
            }

            _made[good] = missing;
            work += ((missing * catalog.Goods[good].Work) + Catalog.Unit - 1) / Catalog.Unit;
            foreach (var (input, amount) in catalog.Inputs[good])
            {
                _need[input] += missing * amount;
            }
        }

        return work <= budget ? work : null;

        long Part(long total) => (total * (done + steps) / bill.Size) - (total * done / bill.Size);
    }
}
