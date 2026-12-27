using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Leads aircraft for the computer's countries: which ones to build, what they do and from where. Like <see cref="AiSystem"/>
/// it acts only through commands.
/// </summary>
internal sealed class AiAirForce(GameState state, AirSystem air, Func<GameCommand, CommandResult> execute)
{
    private const int HoursPerDay = 24;

    /// <summary>A country at war looks for better airfields once in this many days.</summary>
    private const int PlanDays = 3;

    /// <summary>Countries with less industry build no aircraft.</summary>
    private const int LeastIndustry = 8;

    /// <summary>Only large countries afford heavy bombers.</summary>
    private const int BomberIndustry = 40;

    /// <summary>A country wants one wing for so many divisions on land.</summary>
    private const int DivisionsPerWing = 3;

    /// <summary>One wing of fighters in this many protects the capital.</summary>
    private const int GuardEvery = 3;

    /// <summary>Airfields should be this near to the target, in percent of the range.</summary>
    private const int WantedRangePercent = 75;

    /// <summary>The type of the next wing, or null if it is the turn of something else.</summary>
    /// <param name="country">The country.</param>
    /// <param name="industry">Its factories.</param>
    /// <param name="types">What it can raise, without everything that is out of date.</param>
    public UnitTypeDefinition? ChooseWing(CountryId country, int industry, UnitTypeDefinition[] types)
    {
        var wings = state.ArmyOf(country).Where(division => division.Type.IsAir).ToLookup(division => division.Type.Symbol);
        if (industry < LeastIndustry || state.Economies[state.World.IndexOf(country)].LacksFuel
            || (wings.Sum(group => group.Count()) + 1) * DivisionsPerWing > state.ArmyOf(country).Count(division => division.Type.IsLand))
        {
            return null;
        }

        // Three fighters and three attack aircraft for every heavy bomber.
        return types.Where(type => type.IsAir && (type.Symbol != UnitSymbol.Bomber || industry >= BomberIndustry))
            .OrderBy(type => wings[type.Symbol].Count() * (type.Symbol == UnitSymbol.Bomber ? 3 : 1))
            .ThenBy(type => type.Symbol).ThenBy(type => type.Id)
            .FirstOrDefault();
    }

    public void Act(CountryId country, GameTime time, int index)
    {
        if (((time.HoursSinceStart / HoursPerDay) + index) % PlanDays != 0 || !state.EnemiesOf(country).Any())
        {
            return;
        }

        Division[] wings = [.. state.ArmyOf(country).Where(division => division.Type.IsAir && division.Path.Count == 0 && !division.IsRetreating)];
        if (wings.Length == 0)
        {
            return;
        }

        var front = FindFront(country);
        var capital = state.World.IndexOf(state.World.GetCountry(country).CapitalProvince);
        var guards = wings.Where((wing, _) => wing.Type.Symbol == UnitSymbol.Fighter).Where((_, i) => i % GuardEvery == GuardEvery - 1).ToHashSet();
        var ships = air.FindTargets(country, AirMission.NavalStrike).Where(target => target.Value > 0).ToArray();
        var factories = wings.Any(wing => wing.Type.Symbol == UnitSymbol.Bomber)
            ? air.FindTargets(country, AirMission.Bombing).Where(target => target.Value > 0).OrderByDescending(target => target.Value).ThenBy(target => target.Place).ToArray()
            : [];
        foreach (var wing in wings)
        {
            var goal = guards.Contains(wing) ? capital : front;
            var mission = wing.Type.UsualMission;
            if (mission == AirMission.GroundSupport
                && (front is null || state.Graph.GetDirectDistance(wing.Location, front.Value) > wing.Type.Range)
                && ships.Any(target => air.CanReach(wing.Type, wing.Location, target.Place)))
            {
                // Nothing to do on land from here, but there is something at sea.
                mission = AirMission.NavalStrike;
            }
            else if (mission == AirMission.Bombing)
            {
                goal = factories.Select(target => (int?)target.Place).FirstOrDefault(place => FindAirfield(country, wing, place!.Value) is not null);
            }

            if (wing.Mission != mission)
            {
                execute(new SetAirMission(country, wing.Id, mission));
            }

            if (goal is { } place && !IsNear(wing, wing.Location, place) && FindAirfield(country, wing, place) is { } airfield && airfield != wing.Location)
            {
                execute(new MoveDivision(country, wing.Id, state.World.Provinces[airfield].Id));
            }
        }
    }

    private bool IsNear(Division wing, int airfield, int place) =>
        state.Graph.GetDirectDistance(airfield, place) <= wing.Type.Range * WantedRangePercent / 100;

    /// <summary>
    /// The province at the enemy where most troops of the own side are. Without a border it is the coast that is nearest to the enemy's capital.
    /// </summary>
    private int? FindFront(CountryId country)
    {
        (int? best, var most) = (null, -1);
        for (var province = 0; province < state.Graph.Provinces; province++)
        {
            if (state.IsFriendly(country, province)
                && state.Graph.GetNeighbours(province).Any(link => state.IsAtWar(country, state.World.GetController(link.Province))))
            {
                // An ally that stays out of the war has troops there, but no front.
                var troops = state.DivisionsIn(province).Count(division => division.Type.IsLand && (division.Owner == country
                    || (state.IsAllied(country, division.Owner) && state.EnemiesOf(division.Owner).Any(enemy => state.IsAtWar(country, enemy)))));
                if (troops > most)
                {
                    (best, most) = (province, troops);
                }
            }
        }

        if (best is not null)
        {
            return best;
        }

        var enemy = state.EnemiesOf(country).OrderByDescending(state.PowerOf).ThenBy(other => other).First();
        var goal = state.World.IndexOf(state.World.GetCountry(enemy).CapitalProvince);
        return Enumerable.Range(0, state.Graph.Provinces)
            .Where(province => state.IsFriendly(country, province))
            .OrderBy(province => state.Graph.GetDirectDistance(province, goal)).ThenBy(province => province)
            .Select(province => (int?)province).FirstOrDefault();
    }

    /// <summary>The airfield with room that is nearest to a goal. Provinces at the enemy are too dangerous if there is another one.</summary>
    private int? FindAirfield(CountryId country, Division wing, int goal) => Enumerable.Range(0, state.Graph.Provinces)
        .Where(province => IsNear(wing, province, goal)
            && state.IsFriendly(country, province)
            && (province == wing.Location || state.CountWings(province) < state.WingsFor(province))
            && state.GetSupplyIn(country, province) > 0)
        .OrderBy(province => state.Graph.GetNeighbours(province).Any(link => state.IsAtWar(country, state.World.GetController(link.Province))))
        .ThenBy(province => state.Graph.GetDirectDistance(province, goal)).ThenBy(province => province)
        .Select(province => (int?)province)
        .FirstOrDefault();
}
