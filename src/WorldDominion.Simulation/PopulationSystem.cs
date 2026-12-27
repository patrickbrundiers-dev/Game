using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Counts the inhabitants of every province once a month. They grow as the scenario expects for their part of the world.
/// Money for the people helps, occupied provinces do not grow, and the fallen are missing at home.
/// </summary>
internal sealed class PopulationSystem(GameState state, WorldData scenario) : ISimulationSystem
{
    private const int HoursPerDay = 24;
    private const int Days = 30;
    private const int DaysPerYear = 365;

    /// <summary>Growth is counted in new inhabitants for so many.</summary>
    private const int People = 100_000;

    /// <summary>What the best care for the people adds to the growth.</summary>
    private const int MostSocialGrowth = 300;

    /// <summary>A war can cost at most one in so many inhabitants per month.</summary>
    private const int LeastSurvivors = 20;

    private readonly PopulationRegion[] _regions = [.. scenario.PopulationRegions];
    private readonly int[] _regionOf = FindRegions(state, scenario);

    /// <summary>What money for the people adds to the growth, for a level in thousandths of a percent.</summary>
    public static int GetSocialGrowth(int level) => (int)((long)MostSocialGrowth * level / CountryEconomy.FullLevel);

    public void Tick(GameTime time)
    {
        if (time.HoursSinceStart % (Days * HoursPerDay) != 0)
        {
            return;
        }

        var rates = GetRates(time);
        for (var province = 0; province < _regionOf.Length; province++)
        {
            Grow(province, GetRate(province, rates));
        }

        for (var country = 0; country < state.Economies.Count; country++)
        {
            if (state.Economies[country].Mourned > 0)
            {
                Mourn(country);
            }
        }

        state.Industry.Forget();
    }

    /// <summary>Lets the population of all provinces grow in peace from the start of the scenario until now.</summary>
    public void Begin(GameTime start)
    {
        const int Hours = Days * HoursPerDay;
        for (var hour = (start.HoursSinceStart + Hours - 1) / Hours * Hours; hour < state.Now.HoursSinceStart; hour += Hours)
        {
            var rates = GetRates(new GameTime(hour));
            for (var province = 0; province < _regionOf.Length; province++)
            {
                Grow(province, _regionOf[province] < 0 ? 0 : rates[_regionOf[province]]);
            }
        }
    }

    /// <summary>How a province grows now.</summary>
    public int GetGrowth(int province) => GetRate(province, GetRates(state.Now));

    /// <summary>How the provinces of a country grow now, on average over its inhabitants.</summary>
    public int GetGrowth(CountryId country)
    {
        var (rates, people, growth) = (GetRates(state.Now), 0L, 0L);
        for (var province = 0; province < _regionOf.Length; province++)
        {
            if (state.World.GetOwner(province) == country && state.World.GetController(province) == country)
            {
                var count = state.World.GetPopulation(province) / Catalog.Unit;
                people += count;
                growth += count * GetRate(province, rates);
            }
        }

        return people == 0 ? 0 : (int)(growth / people);
    }

    private static int[] FindRegions(GameState state, WorldData scenario)
    {
        var numbers = scenario.PopulationRegions.Select((region, i) => (region.Id, Number: i)).ToDictionary(entry => entry.Id, entry => entry.Number);
        return [.. state.World.Provinces.Select(province => province.Region is { } region ? numbers[region] : -1)];
    }

    private int[] GetRates(GameTime time) => [.. _regions.Select(region => Interpolate(region.Growth, time))];

    private static int Interpolate(IReadOnlyList<GrowthRate> growth, GameTime time)
    {
        var date = time.ToDateTime();
        var month = (date.Year * 12) + date.Month - 1;
        for (var i = 0; i < growth.Count; i++)
        {
            var to = growth[i].Year * 12;
            if (month < to)
            {
                var from = i == 0 ? 0 : growth[i - 1].Year * 12;
                return i == 0 ? growth[0].Rate : ((growth[i - 1].Rate * (to - month)) + (growth[i].Rate * (month - from))) / (to - from);
            }
        }

        return growth.Count == 0 ? 0 : growth[^1].Rate;
    }

    private int GetRate(int province, int[] rates)
    {
        if (_regionOf[province] < 0)
        {
            return 0;
        }

        var (rate, owner) = (rates[_regionOf[province]], state.World.GetOwnerIndex(province));
        return owner == state.World.GetControllerIndex(province)
            ? rate + GetSocialGrowth(state.Economies[owner].Spending.SocialLevel)
            : Math.Min(rate, 0);
    }

    private void Grow(int province, int rate)
    {
        var people = state.World.GetPopulation(province);
        state.World.SetPopulation(province, people + (people * rate / DaysPerYear * Days / People));
    }

    /// <summary>Takes the fallen from the provinces that are most like the capital, so that colonies do not pay for the wars of others.</summary>
    private void Mourn(int country)
    {
        var economy = state.Economies[country];
        var region = _regionOf[state.World.IndexOf(state.World.Countries[country].CapitalProvince)];
        var homes = Enumerable.Range(0, _regionOf.Length)
            .Where(province => state.World.GetOwnerIndex(province) == country && _regionOf[province] == region).ToArray();
        var people = homes.Sum(state.World.GetPopulation);
        if (people > 0)
        {
            var fallen = Math.Min(economy.Mourned * Catalog.Unit, people / LeastSurvivors);
            foreach (var province in homes)
            {
                var part = state.World.GetPopulation(province);
                state.World.SetPopulation(province, part - (long)((Int128)fallen * part / people));
            }
        }

        economy.Mourned = 0;
    }
}
