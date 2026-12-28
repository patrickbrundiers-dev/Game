using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Lets satisfaction and support change once a month, holds elections and overthrows governments that hardly anybody wants.</summary>
internal sealed class PoliticsSystem(GameState state) : ISimulationSystem
{
    private const int HoursPerDay = 24;
    private const int MonthDays = 30;
    private const int MonthsPerYear = 12;

    /// <summary>Part of the way to its goal that satisfaction goes in a month, and the same for support.</summary>
    private const int SatisfactionMonths = 8;
    private const int SupportMonths = 12;

    /// <summary>Every fallen soldier for a thousand inhabitants adds this much weariness, and every month takes a part of it.</summary>
    private const int WearinessPerFallen = 60;
    private const int WearinessMonths = 20;

    /// <summary>What chance does to the support of a movement in a month and on an election day, in thousandths.</summary>
    private const int MonthlyNoise = 5;
    private const int ElectionNoise = 30;

    /// <summary>What an election does to the satisfaction.</summary>
    private const int NewHope = 40;
    private const int Confirmed = 20;

    /// <summary>Nobody votes during a war. The election is held so many days later.</summary>
    private const int DelayDays = 60;

    /// <summary>Chance per month in 10,000 that a government falls, for every point below the limit.</summary>
    private const int ChancePerPoint = 2;
    private const int ChanceRange = 10_000;

    /// <summary>What is left of it if the police act against opponents, in percent.</summary>
    private const int RepressedPercent = 35;

    /// <summary>Movements that believe in force take power more often than their support suggests.</summary>
    private const int ForceWeight = 3;

    /// <summary>Factories in the capital that stand still after fights for the power, in thousandths.</summary>
    private const int Damage = 200;

    /// <summary>Domestic politics as they are at a time. In a game that began earlier, history up to then has happened.</summary>
    public static void Begin(GameState state, GameTime now, GameTime start)
    {
        if (state.Catalog.Politics is not { } rules || now <= start)
        {
            return;
        }

        foreach (var definition in state.Events.Dated.Where(definition => definition.From <= now))
        {
            var effects = definition.Choices.MaxBy(choice => choice.Weight)?.Effects ?? [];
            foreach (var effect in effects.Where(effect => effect.Kind == EventEffectKind.Government))
            {
                var politics = state.Politics[state.World.IndexOf(definition.Country!.Value)]!;
                PoliticsRulebook.Begin(state, politics, PoliticsRulebook.IndexOf(rules, effect.Party!.Value), effect.Form ?? politics.Form);
            }
        }

        // Not everybody votes at once.
        for (var country = 0; country < state.Politics.Count; country++)
        {
            var politics = state.Politics[country]!;
            if (politics.Form == GovernmentForm.Democracy && !(politics.NextElection > now))
            {
                politics.NextElection = PoliticsRulebook.After(now, MonthDays * (1 + (country % politics.ElectionMonths)));
            }
        }
    }

    public void Tick(GameTime time)
    {
        if (state.Catalog.Politics is not { } rules || time.HoursSinceStart % HoursPerDay != 0)
        {
            return;
        }

        var isMonth = time > GameTime.Start && time.HoursSinceStart / HoursPerDay % MonthDays == 0;
        for (var country = 0; country < state.Politics.Count; country++)
        {
            var politics = state.Politics[country]!;
            if (state.Industry[country].Provinces == 0)
            {
                continue;
            }

            Pay(politics, state.Economies[country]);
            if (politics.Form == GovernmentForm.Democracy)
            {
                politics.NextElection ??= PoliticsRulebook.After(state.Now, MonthDays * (1 + (country % politics.ElectionMonths)));
                if (politics.NextElection <= state.Now)
                {
                    Vote(rules, country, politics);
                }
            }

            if (isMonth)
            {
                CloseMonth(rules, country, politics);
            }
        }

        if (isMonth)
        {
            state.Industry.Forget();
        }
    }

    /// <summary>Everything about domestic politics, ready for display, or null if the scenario has no rules for them.</summary>
    public PoliticsInfo? Describe(int country)
    {
        if (state.Catalog.Politics is not { } rules || state.Politics[country] is not { } politics)
        {
            return null;
        }

        var id = state.World.Countries[country].Id;
        var economy = state.Economies[country];
        var taxes = economy.Budget.Taxes > 0
            ? economy.Budget.Taxes
            : EconomySystem.GetIncome(state.Industry[country].Output, economy.Mode);
        SatisfactionReason[] reasons = [.. PoliticsRulebook.GetReasons(state, country).Where(reason => reason.Points != 0)];
        return new PoliticsInfo(
            ToSnapshot(state, country)!,
            [.. rules.Parties.Select((party, i) => new PartyInfo(party, politics.Names[i], politics.Support[i], i == politics.Ruling))
                .OrderByDescending(party => party.Permille).ThenBy(party => party.Definition.Id)],
            Math.Clamp(reasons.Sum(reason => reason.Points), 0, Politics.Full),
            [.. reasons.OrderByDescending(reason => Math.Abs(reason.Points)).ThenBy(reason => reason.Kind)],
            (PoliticsRulebook.GetOutput(rules, politics) - Catalog.Unit) / 10,
            GetYearlyChance(GetChance(rules, politics)),
            PoliticsRulebook.GetLimit(rules, politics.Form),
            [.. Enum.GetValues<DomesticPolicy>().Select(policy => PoliticsRulebook.GetCost(policy, taxes))],
            PoliticsRulebook.CheckElection(state, id),
            PoliticsRulebook.CheckForm(state, id, GovernmentForm.Democracy),
            PoliticsRulebook.CheckForm(state, id, PoliticsRulebook.GetFormWithoutElections(rules.Parties[politics.Ruling])));
    }

    /// <summary>What has to be saved about a country, or null if the scenario has no rules for it.</summary>
    public static Politics? ToSnapshot(GameState state, int country) =>
        state.Catalog.Politics is not { } rules || state.Politics[country] is not { } politics ? null : new Politics(
            state.World.Countries[country].Id,
            politics.Form,
            rules.Parties[politics.Ruling].Id,
            politics.RulingSince,
            politics.Satisfaction,
            politics.Weariness,
            politics.NewFallen,
            politics.Policy,
            politics.NextElection,
            politics.FormSince,
            [.. rules.Parties.Select((party, i) => new PartySupport(party.Id, politics.Support[i]))]);

    private static void Pay(CountryPolitics politics, CountryEconomy economy)
    {
        var cost = PoliticsRulebook.GetCost(politics.Policy, economy.Budget.Taxes);
        if (cost > economy.Money)
        {
            // Without money it comes to an end.
            (politics.Policy, cost) = (DomesticPolicy.None, 0);
        }

        economy.Money -= cost;
        economy.Budget = economy.Budget with { DomesticPolicy = cost };
    }

    private void Vote(PoliticsRules rules, int country, CountryPolitics politics)
    {
        var id = state.World.Countries[country].Id;
        if (state.EnemiesOf(id).Any())
        {
            politics.NextElection = PoliticsRulebook.After(state.Now, DelayDays);
            return;
        }

        politics.SetSupport([.. politics.Support.Select(support => (long)Math.Max(0, support + Draw(ElectionNoise)))]);
        var (previous, winner) = (politics.Ruling, PoliticsRulebook.FindWinner(rules, politics.Support));
        if (winner != previous)
        {
            (politics.Ruling, politics.RulingSince) = (winner, state.Now);
        }

        politics.NextElection = After(state.Now, politics.ElectionMonths);
        PoliticsRulebook.Please(state, politics, winner == previous ? Confirmed : NewHope);
        state.Report(new ElectionHeld(state.Now, id, rules.Parties[winner].Id, rules.Parties[previous].Id, politics.Support[winner] / 10));
    }

    private void CloseMonth(PoliticsRules rules, int country, CountryPolitics politics)
    {
        var people = Math.Max(1, state.Industry[country].Population);
        politics.Weariness = (int)Math.Min(
            Politics.MostWeariness,
            (politics.Weariness * (WearinessMonths - 1L) / WearinessMonths) + (politics.NewFallen * WearinessPerFallen / people));
        politics.NewFallen = 0;

        var goal = Math.Clamp(PoliticsRulebook.GetReasons(state, country).Sum(reason => reason.Points), 0, Politics.Full);
        politics.Satisfaction += Step(goal - politics.Satisfaction, SatisfactionMonths);

        var wanted = PoliticsRulebook.GetLongRun(rules, politics, state.Now);
        var sum = wanted.Sum();
        politics.SetSupport([.. politics.Support.Select((support, i) =>
            Math.Max(0, (support * 1000L) + (((wanted[i] * 1_000_000 / sum) - (support * 1000L)) / SupportMonths) + (Draw(MonthlyNoise) * 1000L)))]);

        var chance = GetChance(rules, politics);
        if (chance > 0 && state.Events.Draw(ChanceRange) < chance)
        {
            Fall(rules, country, politics);
        }
    }

    /// <summary>Chance per month in 10,000 that the government falls.</summary>
    private static int GetChance(PoliticsRules rules, CountryPolitics politics) =>
        Math.Max(0, PoliticsRulebook.GetLimit(rules, politics.Form) - politics.Satisfaction) * ChancePerPoint
        * (politics.Policy == DomesticPolicy.Repression ? RepressedPercent : 100) / 100;

    /// <summary>The same for a whole year, in percent.</summary>
    private static int GetYearlyChance(int monthly)
    {
        var stays = (long)ChanceRange;
        for (var month = 0; month < MonthsPerYear; month++)
        {
            stays = stays * (ChanceRange - monthly) / ChanceRange;
        }

        return (int)((ChanceRange - stays + 50) / 100);
    }

    /// <summary>In a democracy only the enemies of elections use force. Everywhere else, everybody but the rulers can win.</summary>
    private void Fall(PoliticsRules rules, int country, CountryPolitics politics)
    {
        long[] weights = [.. rules.Parties.Select((party, i) => i == politics.Ruling ? 0L
            : party.Form != GovernmentForm.Democracy ? politics.Support[i] * ForceWeight
            : politics.Form == GovernmentForm.Democracy ? 0L
            : politics.Support[i])];
        if (weights.Sum() == 0)
        {
            return;
        }

        var party = state.Events.DrawByWeight(weights);
        var capital = state.World.IndexOf(state.World.Countries[country].CapitalProvince);
        state.SetDamage(capital, Math.Max(state.World.GetDamage(capital), Damage));
        PoliticsRulebook.Overthrow(state, country, party);
    }

    private int Draw(int noise) => state.Events.Draw((2 * noise) + 1) - noise;

    /// <summary>A part of a way, but at least one point as long as something is left.</summary>
    private static int Step(int way, int parts) => way == 0 ? 0 : Math.Abs(way) < parts ? Math.Sign(way) : way / parts;

    private static GameTime After(GameTime time, int months)
    {
        var date = time.ToDateTime();
        return date.Year >= GameTime.End.ToDateTime().Year - 100 ? GameTime.End : GameTime.FromDateTime(date.AddMonths(months));
    }
}
