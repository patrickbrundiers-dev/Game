using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>What people think of their government, and how governments change. Everything here is without chance.</summary>
internal static class PoliticsRulebook
{
    private const int HoursPerDay = 24;

    /// <summary>Without elections, people lose patience after so many years, a little more every year.</summary>
    private const int HoursPerYear = 365 * HoursPerDay;
    private const int PatientYears = 15;
    private const int MostYears = 40;
    private const int PointsPerYear = 4;

    /// <summary>Whoever rules without elections does not depend on what the rest of the world thinks, in percent of the start.</summary>
    private const int LeastTrendOfRulers = 80;

    /// <summary>A new government needs three years to arm before it attacks others.</summary>
    private const int ArmingDays = 3 * 365;

    /// <summary>So much less aggression than at the start makes a country peaceful.</summary>
    private const int MilderAggression = 15;

    /// <summary>Support in percent that a government loses per year in a democracy, what it does not lose of it at first, and the most it loses.</summary>
    private const int WearPerYear = 7;
    private const int FreshPercent = 14;
    private const int MostWear = 70;

    /// <summary>Radicals rule after an election only with this support, in thousandths. Otherwise the others form a coalition.</summary>
    private const int RadicalMajority = 400;

    /// <summary>The ruling movement needs this support to abolish elections, in thousandths.</summary>
    private const int AbolishSupport = 400;

    /// <summary>What people think of the change.</summary>
    private const int FreedomPoints = 80;
    private const int AbolishPoints = -120;

    /// <summary>A government that came by force has the hopes of many behind it at first.</summary>
    private const int HopePoints = 500;
    private const int TakeoverSupport = 150;

    /// <summary>The form of government changes at most once in so many days by a decision.</summary>
    private const int FormDays = 365;

    /// <summary>Days until the first free election, and until an election that was brought forward.</summary>
    private const int FirstElectionDays = 180;
    private const int EarlyElectionDays = 60;

    /// <summary>An election is not brought forward if it is so near anyway, or if the last one is not long ago.</summary>
    private const int NearElectionDays = 90;
    private const int PauseDays = 365;

    /// <summary>What a policy costs, in percent of the taxes.</summary>
    private const int ReformPercent = 12;
    private const int PropagandaPercent = 5;
    private const int RepressionPercent = 5;

    /// <summary>Satisfaction from which the output grows, and how many points bring a thousandth.</summary>
    private const int GoodSatisfaction = 600;
    private const int PointsPerGain = 10;

    /// <summary>Satisfaction below which the output falls.</summary>
    private const int PoorSatisfaction = 400;

    /// <summary>What the satisfaction does to the output, in thousandths.</summary>
    public static int GetOutput(PoliticsRules? rules, CountryPolitics? politics) => rules is null || politics is null ? Catalog.Unit
        : politics.Satisfaction < PoorSatisfaction
            ? Catalog.Unit - ((PoorSatisfaction - politics.Satisfaction) * rules.MostLoss * 10 / PoorSatisfaction)
            : Catalog.Unit + (Math.Max(0, politics.Satisfaction - GoodSatisfaction) / PointsPerGain);

    /// <summary>Below this satisfaction a government can be overthrown.</summary>
    public static int GetLimit(PoliticsRules rules, GovernmentForm form) =>
        form == GovernmentForm.Democracy ? rules.DemocracyLimit : rules.UnrestLimit;

    public static int IndexOf(PoliticsRules rules, PartyId id)
    {
        for (var i = 0; i < rules.Parties.Count; i++)
        {
            if (rules.Parties[i].Id == id)
            {
                return i;
            }
        }

        throw new ArgumentException($"There is no movement {id}.", nameof(id));
    }

    /// <summary>How well a movement does with this satisfaction, in percent of what is usual. Radicals live on dissatisfaction.</summary>
    public static int GetMood(PartyDefinition party, int satisfaction) =>
        party.IsRadical ? Math.Clamp(100 + ((Politics.Full / 2 - satisfaction) * 2 / 5), 30, 300) : 100;

    /// <summary>How popular a movement is in the world, in percent of the start.</summary>
    public static int GetTrend(PartyDefinition party, GameTime time)
    {
        var date = time.ToDateTime();
        var month = (date.Year * 12) + date.Month - 1;
        for (var i = 0; i < party.Trend.Count; i++)
        {
            var to = party.Trend[i].Year * 12;
            if (month < to)
            {
                var from = i == 0 ? 0 : party.Trend[i - 1].Year * 12;
                return i == 0 ? party.Trend[0].Percent
                    : ((party.Trend[i - 1].Percent * (to - month)) + (party.Trend[i].Percent * (month - from))) / (to - from);
            }
        }

        return party.Trend.Count == 0 ? 100 : party.Trend[^1].Percent;
    }

    /// <summary>The support that every movement would have in the long run, in any unit.</summary>
    public static long[] GetLongRun(PoliticsRules rules, CountryPolitics politics, GameTime time) =>
        [.. rules.Parties.Select((party, i) => Math.Max(1L, politics.Tradition[i]) * GetMood(party, politics.Satisfaction)
            * (i != politics.Ruling ? GetTrend(party, time) * 100L
                : Math.Max(GetTrend(party, time), politics.Form == GovernmentForm.Democracy ? 0 : LeastTrendOfRulers) * (long)GetBonusOfRulers(politics, time)))];

    /// <summary>Who governs after an election with this result.</summary>
    public static int FindWinner(PoliticsRules rules, IReadOnlyList<int> result)
    {
        var parties = Enumerable.Range(0, result.Count).ToArray();
        var first = parties.MaxBy(party => result[party]);
        return rules.Parties[first].IsRadical && result[first] < RadicalMajority
            ? parties.Where(party => !rules.Parties[party].IsRadical).MaxBy(party => result[party])
            : first;
    }

    /// <summary>Everything that people are satisfied or dissatisfied about.</summary>
    public static IEnumerable<SatisfactionReason> GetReasons(GameState state, int country)
    {
        var (politics, economy) = (state.Politics[country]!, state.Economies[country]);
        yield return new(SatisfactionReasonKind.Usual, 480);
        yield return new(SatisfactionReasonKind.Form, politics.Form switch
        {
            GovernmentForm.Democracy => 30,
            GovernmentForm.Dictatorship => -30,
            _ => 0,
        });
        yield return new(SatisfactionReasonKind.LongRule, politics.Form == GovernmentForm.Democracy ? 0
            : -(int)Math.Clamp(((state.Now.HoursSinceStart - (politics.FormSince?.HoursSinceStart ?? 0)) / HoursPerYear) - PatientYears, 0, MostYears) * PointsPerYear);
        yield return new(SatisfactionReasonKind.Support, Math.Clamp((politics.Support[politics.Ruling] - 300) / 4, -60, 100));
        yield return new(SatisfactionReasonKind.Social, (int)(economy.Spending.SocialLevel * 200L / CountryEconomy.FullLevel));
        yield return new(SatisfactionReasonKind.Crisis, -economy.Finances.Crisis * 250 / Finances.WorstCrisis);
        yield return new(SatisfactionReasonKind.Armament, economy.Mode switch
        {
            EconomyMode.Peace => 0,
            EconomyMode.Rearmament => -20,
            _ => -60,
        });
        yield return new(SatisfactionReasonKind.War, state.EnemiesOf(state.World.Countries[country].Id).Any() ? -30 : 0);
        yield return new(SatisfactionReasonKind.Fallen, -politics.Weariness);
        yield return new(SatisfactionReasonKind.Occupied, -GetOccupiedPercent(state, country) * 2);
        yield return new(SatisfactionReasonKind.Policy, politics.Policy switch
        {
            DomesticPolicy.Reforms => 100,
            DomesticPolicy.Propaganda => 30,
            DomesticPolicy.Repression => -50,
            _ => 0,
        });
    }

    /// <summary>What a policy costs per day.</summary>
    public static long GetCost(DomesticPolicy policy, long taxes) => taxes * policy switch
    {
        DomesticPolicy.Reforms => ReformPercent,
        DomesticPolicy.Propaganda => PropagandaPercent,
        DomesticPolicy.Repression => RepressionPercent,
        _ => 0,
    } / 100;

    /// <summary>How the computer's countries are led under this government, compared with the one of the start.</summary>
    public static int GetAggression(GameState state, CountryDefinition country) =>
        state.Catalog.Politics is not { } rules || state.Politics[state.World.IndexOf(country.Id)] is not { } politics ? country.Ai.Aggression
            : Math.Clamp(country.Ai.Aggression + rules.Parties[politics.Ruling].Aggression - rules.Parties[politics.StartRuling].Aggression, 0, 100);

    /// <summary>
    /// Whether a government is so much less aggressive than that of the start that it gives up its war goals, looks for no other
    /// victims and attacks no rival by itself.
    /// </summary>
    public static bool IsMuchMilder(GameState state, CountryDefinition country) =>
        GetAggression(state, country) < country.Ai.Aggression - MilderAggression;

    /// <summary>From when on a country looks for victims. A government that is more aggressive than that of the start has to arm first.</summary>
    public static GameTime GetExpansionFrom(GameState state, CountryDefinition country)
    {
        var armed = GetAggression(state, country) > country.Ai.Aggression && state.Politics[state.World.IndexOf(country.Id)]?.RulingSince is { } since
            ? After(since, ArmingDays)
            : country.Ai.ExpansionFrom;
        return armed > country.Ai.ExpansionFrom ? armed : country.Ai.ExpansionFrom;
    }

    public static CommandResult SetPolicy(GameState state, SetDomesticPolicy command)
    {
        if (!Enum.IsDefined(command.Policy) || state.Politics[state.World.IndexOf(command.Issuer)] is not { } politics)
        {
            return CommandResult.InvalidValue;
        }

        if (command.Policy == DomesticPolicy.Repression && politics.Form == GovernmentForm.Democracy)
        {
            return CommandResult.NotInDemocracy;
        }

        politics.Policy = command.Policy;
        return CommandResult.Accepted;
    }

    public static CommandResult CheckElection(GameState state, CountryId country)
    {
        if (state.Politics[state.World.IndexOf(country)] is not { Form: GovernmentForm.Democracy } politics)
        {
            return CommandResult.NoDemocracy;
        }

        if (state.EnemiesOf(country).Any())
        {
            return CommandResult.NotInWar;
        }

        // The last one can lie before the start of the calendar.
        var daysLeft = ((politics.NextElection ?? state.Now).HoursSinceStart - state.Now.HoursSinceStart) / HoursPerDay;
        return daysLeft <= NearElectionDays || daysLeft > (politics.ElectionMonths * 30) - PauseDays
            ? CommandResult.ChangedRecently
            : CommandResult.Accepted;
    }

    public static CommandResult Call(GameState state, CallElection command)
    {
        var check = CheckElection(state, command.Issuer);
        if (check == CommandResult.Accepted)
        {
            state.Politics[state.World.IndexOf(command.Issuer)]!.NextElection = After(state.Now, EarlyElectionDays);
        }

        return check;
    }

    public static CommandResult CheckForm(GameState state, CountryId country, GovernmentForm form)
    {
        if (state.Catalog.Politics is not { } rules || state.Politics[state.World.IndexOf(country)] is not { } politics || politics.Form == form)
        {
            return CommandResult.InvalidValue;
        }

        if (politics.FormSince is { } since && After(since, FormDays) > state.Now)
        {
            return CommandResult.ChangedRecently;
        }

        return form == GovernmentForm.Democracy ? CommandResult.Accepted
            : politics.Form != GovernmentForm.Democracy || form != GetFormWithoutElections(rules.Parties[politics.Ruling]) ? CommandResult.InvalidValue
            : politics.Support[politics.Ruling] < AbolishSupport ? CommandResult.NoSupport
            : CommandResult.Accepted;
    }

    /// <summary>Movements that believe in elections can rule without them all the same.</summary>
    public static GovernmentForm GetFormWithoutElections(PartyDefinition party) =>
        party.Form == GovernmentForm.Democracy ? GovernmentForm.Authoritarian : party.Form;

    public static CommandResult Change(GameState state, ChangeGovernmentForm command)
    {
        var check = CheckForm(state, command.Issuer, command.Form);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        var politics = state.Politics[state.World.IndexOf(command.Issuer)]!;
        Begin(state, politics, politics.Ruling, command.Form);
        Please(state, politics, command.Form == GovernmentForm.Democracy ? FreedomPoints : AbolishPoints);
        state.Report(new GovernmentFormChanged(state.Now, command.Issuer, state.Catalog.Politics!.Parties[politics.Ruling].Id, command.Form));
        return CommandResult.Accepted;
    }

    /// <summary>Makes people more satisfied at once, or less.</summary>
    public static void Please(GameState state, CountryPolitics politics, int points)
    {
        politics.Satisfaction = Math.Clamp(politics.Satisfaction + points, 0, Politics.Full);
        state.Industry.Forget();
    }

    /// <summary>A movement takes power without an election.</summary>
    public static void Overthrow(GameState state, int country, int party)
    {
        var (politics, rules) = (state.Politics[country]!, state.Catalog.Politics!);
        var previous = politics.Ruling;
        Begin(state, politics, party, rules.Parties[party].Form);
        politics.Satisfaction = Math.Max(politics.Satisfaction, HopePoints);
        politics.Weariness /= 2;
        politics.Policy = DomesticPolicy.None;
        AddSupport(politics, party, TakeoverSupport);
        state.Report(new GovernmentOverthrown(
            state.Now, state.World.Countries[country].Id, rules.Parties[party].Id, rules.Parties[previous].Id, politics.Form));
    }

    /// <summary>Lets a movement rule from now on.</summary>
    public static void Begin(GameState state, CountryPolitics politics, int party, GovernmentForm form)
    {
        if (politics.Ruling != party)
        {
            (politics.Ruling, politics.RulingSince) = (party, state.Now);
        }

        if (politics.Form != form)
        {
            (politics.Form, politics.FormSince) = (form, state.Now);
            politics.NextElection = form == GovernmentForm.Democracy ? After(state.Now, FirstElectionDays) : null;
            politics.Policy = form == GovernmentForm.Democracy && politics.Policy == DomesticPolicy.Repression ? DomesticPolicy.None : politics.Policy;
        }

        state.Industry.Forget();
    }

    /// <summary>
    /// The government of a country that exists again. Whoever freed itself votes. Whoever owes its existence to a victor
    /// is governed as the victor wants it.
    /// </summary>
    public static void Found(GameState state, int country, int? victor)
    {
        if (state.Catalog.Politics is not { } rules || state.Politics[country] is not { } politics)
        {
            return;
        }

        politics.Reset();
        (politics.Satisfaction, politics.FormSince, politics.RulingSince) = (HopePoints, state.Now, state.Now);
        politics.SetSupport(GetLongRun(rules, politics, state.Now));
        if (victor is { } other && state.Politics[other] is { Form: GovernmentForm.Dictatorship or GovernmentForm.Authoritarian } model)
        {
            Begin(state, politics, model.Ruling, model.Form);
            AddSupport(politics, model.Ruling, TakeoverSupport);
        }
        else
        {
            var parties = Enumerable.Range(0, rules.Parties.Count).Where(party => !rules.Parties[party].IsRadical);
            politics.Form = GovernmentForm.Monarchy;
            Begin(state, politics, parties.MaxBy(party => politics.Support[party]), GovernmentForm.Democracy);
        }
    }

    public static GameTime After(GameTime time, int days) =>
        new(Math.Clamp(time.HoursSinceStart + ((long)days * HoursPerDay), 0, GameTime.End.HoursSinceStart));

    private static void AddSupport(CountryPolitics politics, int party, int permille) =>
        politics.SetSupport([.. politics.Support.Select((support, i) => support + (i == party ? (long)permille : 0))]);

    /// <summary>People blame those who rule for everything bad and thank them for everything good. Without a free press they hear less of it.
    /// In a democracy they want somebody new after some years.</summary>
    private static int GetBonusOfRulers(CountryPolitics politics, GameTime time) =>
        Math.Clamp(100 + ((politics.Satisfaction - 450) / 4), 75, 150)
        + (politics.Policy == DomesticPolicy.Propaganda ? 30 : 0)
        + (politics.Form switch
        {
            GovernmentForm.Democracy => -(int)Math.Clamp(
                ((time.HoursSinceStart - (politics.RulingSince?.HoursSinceStart ?? 0)) * WearPerYear / HoursPerYear) - FreshPercent, 0, MostWear),
            GovernmentForm.Monarchy => 0,
            _ => 50,
        });

    /// <summary>How much of the country enemies hold, in percent of its provinces.</summary>
    private static int GetOccupiedPercent(GameState state, int country)
    {
        if (!state.Relations.HasWars)
        {
            return 0;
        }

        var (own, lost) = (0, 0);
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            if (state.World.GetOwnerIndex(province) == country)
            {
                own++;
                lost += state.Relations.IsAtWar(country, state.World.GetControllerIndex(province)) ? 1 : 0;
            }
        }

        return own == 0 ? 0 : lost * 100 / own;
    }
}
