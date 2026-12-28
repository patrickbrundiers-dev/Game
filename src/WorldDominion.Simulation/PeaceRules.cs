using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// What happens to the provinces of a country that gave up. They belong to whoever holds them, and each conqueror has some time
/// to give some of them away or to let the loser live on, with duties.
/// </summary>
internal static class PeaceRules
{
    private const int HoursPerDay = 24;

    /// <summary>Whoever decides nothing until then keeps everything.</summary>
    private const int ConferenceDays = 14;

    /// <summary>How long a loser has to pay and to stay disarmed.</summary>
    private const int DutyDays = 10 * 365;

    /// <summary>A disarmed country may have one division for so many inhabitants, within these limits.</summary>
    private const long PeoplePerDivision = 6_000_000;
    private const int LeastDivisions = 2;
    private const int MostDivisions = 10;

    /// <summary>Opens a conference for everyone who took provinces of a loser.</summary>
    /// <param name="state">The state.</param>
    /// <param name="loser">Who gave up.</param>
    /// <param name="enemies">Everyone who was at war with the loser.</param>
    /// <param name="provinces">All its provinces, with their new owners.</param>
    public static void Open(GameState state, CountryId loser, IReadOnlyList<CountryId> enemies, IEnumerable<int> provinces)
    {
        // What a conqueror still had to decide falls to those who conquered it in turn.
        foreach (var key in state.Conferences.Keys.Where(key => key.Victor == loser).ToArray())
        {
            state.Conferences.Remove(key);
        }

        foreach (var taken in provinces.GroupBy(state.World.GetOwner).OrderBy(group => group.Key))
        {
            var victor = taken.Key;
            state.Conferences[(loser, victor)] = new PeaceConference(
                loser,
                victor,
                After(state, ConferenceDays),
                [.. enemies.Where(enemy => enemy != victor).Order()],
                [.. taken.Select(province => state.World.Provinces[province].Id).Order()]);
            state.Report(new ConferenceOpened(state.Now, loser, victor));
        }
    }

    /// <summary>Ends conferences and duties whose time has run out.</summary>
    public static void Expire(GameState state)
    {
        foreach (var conference in state.Conferences.Values.Where(conference => conference.Ends <= state.Now).ToArray())
        {
            Settle(state, new SettlePeace(conference.Victor, conference.Loser, [], 0, false));
        }

        foreach (var duty in state.Relations.Duties.Where(duty => duty.Until <= state.Now).ToArray())
        {
            state.Relations.Remove(duty);
            state.Report(new PeaceDutyEnded(state.Now, duty));
        }
    }

    /// <summary>Everyone who can get provinces of a conference: the loser, whoever fought against it as well, allies of the
    /// conqueror, and the countries whose homeland is among them. Sorted by ID.</summary>
    public static IEnumerable<CountryId> RecipientsOf(GameState state, PeaceConference conference)
    {
        var homes = conference.Provinces.Select(id => state.World.GetHomeIndex(state.World.IndexOf(id))).ToHashSet();
        return state.World.Countries.Select(country => country.Id).Where(country =>
            country != conference.Victor
            && !state.IsAtWar(country, conference.Victor)
            && (country == conference.Loser || homes.Contains(state.World.IndexOf(country))
                || ((conference.Partners.Contains(country) || state.IsAllied(country, conference.Victor)) && state.IsAlive(country))));
    }

    /// <summary>The provinces that can go back to the countries to which they belonged from the start.</summary>
    public static IEnumerable<ProvinceAward> FindHomelands(GameState state, PeaceConference conference)
    {
        foreach (var id in conference.Provinces)
        {
            var province = state.World.IndexOf(id);
            var home = state.World.Countries[state.World.GetHomeIndex(province)];
            if (home.Id != conference.Victor
                && IsHeld(state, conference, province)
                && !state.IsAtWar(home.Id, conference.Victor)
                && (state.IsAlive(home.Id) || IsHeldHere(home.CapitalProvince)))
            {
                yield return new ProvinceAward(id, home.Id);
            }
        }

        bool IsHeldHere(ProvinceId capital) =>
            conference.Provinces.Contains(capital) && IsHeld(state, conference, state.World.IndexOf(capital));
    }

    public static CommandResult Check(GameState state, SettlePeace command)
    {
        if (!state.Conferences.TryGetValue((command.Loser, command.Issuer), out var conference))
        {
            return CommandResult.NoSuchConference;
        }

        if (command.ReparationPercent is < 0 or > PeaceTerms.MostPercent)
        {
            return CommandResult.InvalidValue;
        }

        var recipients = RecipientsOf(state, conference).ToHashSet();
        var given = new HashSet<ProvinceId>();
        foreach (var (id, country) in command.Awards)
        {
            if (!state.World.TryGetIndex(id, out var province))
            {
                return CommandResult.UnknownProvince;
            }

            if (!conference.Provinces.Contains(id) || !IsHeld(state, conference, province))
            {
                return CommandResult.NotYourProvince;
            }

            if (!given.Add(id))
            {
                return CommandResult.InvalidValue;
            }

            if (!recipients.Contains(country))
            {
                return CommandResult.InvalidCountry;
            }
        }

        // A loser can only depend on the conqueror if it lives on, either in what it gets or in what nobody took.
        if (command.AsSubject && !state.IsAlive(command.Loser) && !command.Awards.Any(award => award.Country == command.Loser))
        {
            return CommandResult.CapitalNeeded;
        }

        if (command.AsSubject && state.Relations.FindDependency(command.Issuer) is not null)
        {
            return CommandResult.Dependent;
        }

        foreach (var group in command.Awards.GroupBy(award => award.Country))
        {
            var capital = state.World.GetCountry(group.Key).CapitalProvince;
            if (!state.IsAlive(group.Key) && !group.Any(award => award.Province == capital))
            {
                return CommandResult.CapitalNeeded;
            }
        }

        return CommandResult.Accepted;
    }

    public static CommandResult Settle(GameState state, SettlePeace command)
    {
        var check = Check(state, command);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        var (loser, victor) = (command.Loser, command.Issuer);
        state.Conferences.Remove((loser, victor));
        foreach (var group in command.Awards.GroupBy(award => award.Country).OrderBy(group => group.Key))
        {
            int[] provinces = [.. group.Select(award => state.World.IndexOf(award.Province)).Order()];
            if (!state.IsAlive(group.Key))
            {
                Restore(state, group.Key, loser, victor, provinces);
                continue;
            }

            foreach (var province in provinces)
            {
                state.SetController(province, group.Key);
                state.SetOwner(province, group.Key);
            }
        }

        var isAlive = state.IsAlive(loser) && !state.IsAtWar(loser, victor);
        if (isAlive)
        {
            if (!state.Relations.IsBound(loser, victor))
            {
                DiplomacyRules.PromisePeace(state, loser, victor, Independence.PeaceDays);
            }

            if (command.AsSubject)
            {
                DependencyRules.Begin(state, loser, victor, DependencyRules.AutonomyAfterDefeat);
            }

            if (command.ReparationPercent > 0 || command.Disarm)
            {
                state.Relations.Add(new PeaceDuty(loser, victor, command.ReparationPercent, command.Disarm, After(state, DutyDays)));
            }
        }

        state.ForgetAllSupply();
        Settlement.Settle(state);
        state.Report(new PeaceSettled(
            state.Now, loser, victor, isAlive, command.Awards.Count, isAlive ? command.ReparationPercent : 0, isAlive && command.Disarm));
        return CommandResult.Accepted;
    }

    /// <summary>Whether a country may have only a small army now.</summary>
    public static bool IsDisarmed(GameState state, CountryId country) =>
        state.Relations.Duties.Any(duty => duty.Country == country && duty.IsDisarmed);

    /// <summary>The most divisions that a disarmed country may have.</summary>
    public static int GetMostDivisions(GameState state, CountryId country) => (int)Math.Clamp(
        state.Industry[state.World.IndexOf(country)].Population * 1000 / PeoplePerDivision, LeastDivisions, MostDivisions);

    /// <summary>Whether the peace allows a country to raise a type at all: only troops on land that need no fuel.</summary>
    public static bool Allows(GameState state, CountryId country, UnitTypeDefinition type) =>
        !IsDisarmed(state, country) || (type.IsLand && type.DailyNeeds.Count == 0);

    /// <summary>Whether the peace allows a country another division, together with those that it has ordered.</summary>
    public static bool AllowsMore(GameState state, CountryId country) =>
        !IsDisarmed(state, country)
        || state.ArmyOf(country).Count + state.Economies[state.World.IndexOf(country)].Queue.Count < GetMostDivisions(state, country);

    /// <summary>Losers and dependent countries pay their share of the taxes of the day, but the soldiers get their money first.</summary>
    public static void PayReparations(GameState state)
    {
        foreach (var duty in state.Relations.Duties)
        {
            Pay(duty.Country, duty.To, duty.Percent);
        }

        foreach (var dependency in state.Relations.Dependencies)
        {
            Pay(dependency.Subject, dependency.Overlord, dependency.TributePercent);
        }

        void Pay(CountryId country, CountryId receiver, int percent)
        {
            var (from, to) = (state.Economies[state.World.IndexOf(country)], state.Economies[state.World.IndexOf(receiver)]);
            var left = Math.Max(0, from.Money - EconomySystem.GetPay(state.ArmyOf(country)));
            var amount = Math.Min(left, from.Budget.Taxes * percent / 100);
            from.Money -= amount;
            to.Money += amount;
            from.Budget = from.Budget with { Reparations = from.Budget.Reparations - amount };
            to.Budget = to.Budget with { Reparations = to.Budget.Reparations + amount };
        }
    }

    private static bool IsHeld(GameState state, PeaceConference conference, int province) =>
        state.World.GetOwner(province) == conference.Victor && state.World.GetController(province) == conference.Victor;

    private static void Restore(GameState state, CountryId country, CountryId loser, CountryId victor, int[] provinces)
    {
        // Whoever was conquered by the loser before learned from it. The loser itself learns nothing from its defeat.
        Independence.Restore(state, state.World.IndexOf(country), victor, country == loser ? null : loser, provinces);
        PoliticsRulebook.Found(state, state.World.IndexOf(country), state.World.IndexOf(victor));
        if (country != loser)
        {
            state.Memories.Add(new Memory(country, victor, MemoryKind.Helped, state.Now));
            state.Report(new CountryLiberated(state.Now, country, victor));
        }
    }

    private static GameTime After(GameState state, int days) =>
        new(Math.Min(state.Now.HoursSinceStart + (days * HoursPerDay), GameTime.End.HoursSinceStart));
}
