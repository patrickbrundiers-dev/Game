using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Lets every country work on its next technology once a day. More factories bring more points, but only by the square root,
/// so small countries fall behind without losing touch. Whoever is ahead of the time pays more, and whatever others know
/// already is cheaper. A technology that the country developed in history is cheaper too, and its time comes in the year in
/// which the country had it.
/// </summary>
internal sealed class ResearchSystem(GameState state) : ISimulationSystem
{
    /// <summary>Points per day of a country without any factory, in thousandths.</summary>
    private const int BaseOutput = 500;

    /// <summary>Additional price for every year that a technology is ahead of its time.</summary>
    private const int EarlyPercentPerYear = 40;

    /// <summary>Discount for every country that knows a technology, and how many of them count.</summary>
    private const int SpreadPercent = 6;
    private const int SpreadCountries = 10;

    /// <summary>Advantage in a branch in which the country is strong.</summary>
    private const int StrengthPercent = 125;

    /// <summary>Advantage with a technology that the country developed itself.</summary>
    private const int OriginPercent = 125;

    /// <summary>A country that chooses on its own begins technologies this long before their time.</summary>
    private const int EarlyDays = 365;

    /// <summary>It prefers its strengths and its own developments as if they were older by this many days.</summary>
    private const int StrengthDays = 3 * 365;

    /// <summary>Without a coast, ships can wait.</summary>
    private const int LandlockedDays = 15 * 365;

    private readonly TechnologyTree _tree = state.Catalog.Technologies;

    /// <summary>Gives a country what is usual at this time: what it knew at the start and everything since then.</summary>
    /// <param name="state">The state.</param>
    /// <param name="country">The number of the country.</param>
    /// <param name="start">When the scenario begins.</param>
    /// <param name="now">The time of the game.</param>
    /// <param name="branch">The part of the tree, or null for all of it.</param>
    public static void Begin(GameState state, int country, GameTime start, GameTime now, ResearchBranch? branch = null)
    {
        var tree = state.Catalog.Technologies;
        var research = state.Research[country];
        var year = state.World.Countries[country].Research.KnownUntil + now.ToDateTime().Year - start.ToDateTime().Year;
        for (var technology = 0; technology < tree.All.Count; technology++)
        {
            if ((branch is null || tree.All[technology].Branch == branch) && !research.Knows(technology) && research.Year[technology] <= year && research.IsOpen(technology))
            {
                research.Learn(technology);
            }
        }
    }

    public void Tick(GameTime time)
    {
        if (time.HoursSinceStart % 24 != 0 || _tree.All.Count == 0)
        {
            return;
        }

        for (var country = 0; country < state.Research.Count; country++)
        {
            if (state.Industry[country].Provinces > 0)
            {
                Work(country);
            }
        }
    }

    /// <summary>What the best equipped science adds, in percent.</summary>
    private const int MostScienceBonus = 40;

    /// <summary>What money for science adds to the points, in percent, for a level in thousandths of a percent.</summary>
    public static int GetScienceBonus(int level) => (int)((long)MostScienceBonus * level / CountryEconomy.FullLevel);

    /// <summary>Points per day, in thousandths.</summary>
    public long GetOutput(int country) =>
        (BaseOutput + SquareRoot(state.Industry[country].Industry * 1_000_000L))
        * state.Research[country].GetPercent(ResearchEffectKind.Research) / 100
        * (100 + GetScienceBonus(state.Economies[country].Spending.ScienceLevel)) / 100;

    /// <summary>What a technology costs a country today, in thousandths of a point.</summary>
    public long GetPrice(int country, int technology)
    {
        var definition = _tree.All[technology];
        var research = state.Research[country];
        var early = Math.Max(0, research.Begin[technology].HoursSinceStart - state.Now.HoursSinceStart) / 24;
        var price = definition.Cost * 1000L * (100 + (early * EarlyPercentPerYear / 365)) / 100;
        price = price * (100 - (SpreadPercent * Math.Min(SpreadCountries, _tree.KnownBy[technology]))) / 100;
        price = research.IsOrigin[technology] ? price * 100 / OriginPercent : price;
        return IsStrong(country, definition.Branch) ? price * 100 / StrengthPercent : price;
    }

    /// <summary>Everything about a country's research, ready for display.</summary>
    public ResearchInfo Describe(int country)
    {
        var (research, output) = (state.Research[country], GetOutput(country));
        return new ResearchInfo(
            output,
            research.IsAutomatic,
            [.. research.Queue.Select(technology => _tree.All[technology].Id)],
            [.. _tree.All.Select((definition, i) =>
            {
                var (price, cost) = (GetPrice(country, i), definition.Cost * 1000L);
                var left = ToOutput(cost - research.Progress[i], price, cost);
                return new TechnologyInfo(
                    definition.Id,
                    research.IsAvailable[i],
                    research.Year[i],
                    research.Knows(i),
                    research.IsOpen(i),
                    research.Knows(i) ? 100 : (int)(research.Progress[i] * 100 / cost),
                    price,
                    research.Knows(i) ? 0 : (int)Math.Min(int.MaxValue, (left + output - 1) / output),
                    _tree.KnownBy[i]);
            })],
            [.. research.GetBonuses()]);
    }

    private void Work(int country)
    {
        var (research, output) = (state.Research[country], GetOutput(country));
        while (output > 0)
        {
            if (research.Queue.Count == 0)
            {
                if (!research.IsAutomatic || Choose(country) is not { } choice)
                {
                    return;
                }

                research.Queue.Add(choice);
            }

            var technology = research.Queue[0];
            var (price, cost) = (GetPrice(country, technology), _tree.All[technology].Cost * 1000L);
            var needed = ToOutput(cost - research.Progress[technology], price, cost);
            if (needed > output)
            {
                research.Progress[technology] += output * cost / price;
                return;
            }

            output -= needed;
            Finish(country, technology);
        }
    }

    private void Finish(int country, int technology)
    {
        var id = state.World.Countries[country].Id;
        state.Research[country].Learn(technology);
        state.Industry.Forget();
        foreach (var division in state.ArmyOf(id))
        {
            // Whoever is faster now does not need longer for the rest of the way than for all of it.
            division.StageHoursLeft = Math.Min(division.StageHoursLeft, state.StageHours(division));
        }

        state.Report(new TechnologyLearned(state.Now, id, _tree.All[technology].Id, _tree.KnownBy[technology] == 1));
    }

    /// <summary>The oldest technology that is open. Strengths and own developments come first, and nothing that lies far in the future.</summary>
    private int? Choose(int country)
    {
        var (research, isLandlocked) = (state.Research[country], state.Industry[country].Ports == 0);
        (int? best, var least) = (null, long.MaxValue);
        for (var technology = 0; technology < _tree.All.Count; technology++)
        {
            var days = (research.Begin[technology].HoursSinceStart - state.Now.HoursSinceStart) / 24;
            if (days > EarlyDays || research.Knows(technology) || !research.IsOpen(technology))
            {
                continue;
            }

            var branch = _tree.All[technology].Branch;
            days += (isLandlocked && branch == ResearchBranch.Navy ? LandlockedDays : 0)
                - (IsStrong(country, branch) || research.IsOrigin[technology] ? StrengthDays : 0);
            if (days < least)
            {
                (best, least) = (technology, days);
            }
        }

        return best;
    }

    private bool IsStrong(int country, ResearchBranch branch) => state.World.Countries[country].Research.Strengths.Contains(branch);

    /// <summary>How many points a part of the cost takes at today's price.</summary>
    private static long ToOutput(long part, long price, long cost) => ((part * price) + cost - 1) / cost;

    /// <summary>The largest whole number whose square is not above the value. Floating point could differ between machines.</summary>
    private static long SquareRoot(long value)
    {
        var (root, bit) = (0L, 1L << 30);
        for (; bit > 0; bit >>= 1)
        {
            if ((root + bit) * (root + bit) <= value)
            {
                root += bit;
            }
        }

        return root;
    }
}
