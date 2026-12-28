using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>When events can happen, and what decisions about them bring about.</summary>
internal static class EventRulebook
{
    private const int HoursPerDay = 24;

    /// <summary>Some factories go on working after every disaster, in thousandths.</summary>
    private const int MostDamage = 800;

    /// <summary>What a usual day brings the treasury.</summary>
    public static long GetIncome(GameState state, CountryId country)
    {
        var index = state.World.IndexOf(country);
        return EconomySystem.GetIncome(state.Industry[index].Output, state.Economies[index].Mode);
    }

    /// <summary>Whether a country can decide like this now.</summary>
    public static CommandResult Check(GameState state, DecideEvent command)
    {
        if (!state.Events.Open.TryGetValue((command.Issuer, command.Event), out var open))
        {
            return CommandResult.NoSuchEvent;
        }

        var choices = state.Events.Get(open.Event).Choices;
        if (command.Choice < 0 || command.Choice >= choices.Count)
        {
            return CommandResult.InvalidValue;
        }

        var days = 0L;
        foreach (var effect in choices[command.Choice].Effects)
        {
            days += effect.Kind == EventEffectKind.Money ? Math.Max(0, -effect.Amount) : effect.Kind == EventEffectKind.Gift ? effect.Amount : 0;
            if (effect.Kind == EventEffectKind.War
                && (effect.Country ?? open.Partner) is { } target
                && DiplomacyRules.CheckWar(state, command.Issuer, target) is var check and not CommandResult.Accepted)
            {
                return check;
            }
        }

        return days * GetIncome(state, command.Issuer) > state.Economies[state.World.IndexOf(command.Issuer)].Money
            ? CommandResult.TooExpensive
            : CommandResult.Accepted;
    }

    /// <summary>The most likely decision that is possible now.</summary>
    public static int GetDefault(GameState state, OpenEvent open) =>
        Enumerable.Range(0, state.Events.Get(open.Event).Choices.Count)
            .Where(choice => Check(state, new DecideEvent(open.Country, open.Event, choice)) == CommandResult.Accepted)
            .MaxBy(choice => state.Events.Get(open.Event).Choices[choice].Weight);

    public static CommandResult Decide(GameState state, DecideEvent command, WorldOrder? order)
    {
        var check = Check(state, command);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        state.Events.Open.Remove((command.Issuer, command.Event), out var open);
        var definition = state.Events.Get(command.Event);
        state.Report(new EventDecided(state.Now, open!, command.Choice, GetImportance(state, definition, command.Issuer)));

        // Every day counts the same, even if one effect changes the industry.
        var income = GetIncome(state, command.Issuer);
        foreach (var effect in definition.Choices[command.Choice].Effects)
        {
            Apply(state, open!, effect, income, order);
        }

        return CommandResult.Accepted;
    }

    /// <summary>Lets an event happen if all its conditions are met.</summary>
    /// <param name="state">The state.</param>
    /// <param name="definition">The event.</param>
    /// <param name="country">Where it happens.</param>
    /// <param name="cause">The country whose decision led to it, if there is one.</param>
    /// <param name="order">The world order.</param>
    public static bool TryOccur(GameState state, WorldEventDefinition definition, CountryId country, CountryId? cause, WorldOrder? order)
    {
        if (!CanOccur(state, definition, country, order)
            || !TryFindPartner(state, definition, country, cause, order, out var partner)
            || !TryFindPlace(state, definition, country, out var province))
        {
            return false;
        }

        var ends = Math.Min(state.Now.HoursSinceStart + (state.Events.Rules.DecisionDays * HoursPerDay), GameTime.End.HoursSinceStart);
        var open = new OpenEvent(definition.Id, country, partner, province, new GameTime(ends));
        state.Events.Past[(definition.Id, country)] = state.Now;
        if (definition.Choices.Count == 0)
        {
            state.Report(new EventDecided(state.Now, open, -1, GetImportance(state, definition, country)));
        }
        else
        {
            state.Events.Open.Add((country, definition.Id), open);
            state.Report(new EventOccurred(state.Now, open));
        }

        return true;
    }

    /// <summary>Whether everything that concerns only the country itself fits.</summary>
    public static bool CanOccur(GameState state, WorldEventDefinition definition, CountryId country, WorldOrder? order) =>
        (definition.Country is null || definition.Country == country)
        && !(definition.From > state.Now) && !(definition.Until <= state.Now)
        && !state.Events.Open.ContainsKey((country, definition.Id))
        && (definition.Trigger == EventTrigger.Decision || !HappenedRecently(state, definition, country))
        && definition.Conditions.All(condition => IsMet(state, condition, country, order));

    private static bool HappenedRecently(GameState state, WorldEventDefinition definition, CountryId country) =>
        state.Events.Past.TryGetValue((definition.Id, country), out var last)
        && (definition.PauseYears == 0 || state.Now.HoursSinceStart - last.HoursSinceStart < definition.PauseYears * 365L * HoursPerDay);

    private static bool IsMet(GameState state, EventCondition condition, CountryId country, WorldOrder? order)
    {
        var index = state.World.IndexOf(country);
        return condition.Kind switch
        {
            EventConditionKind.Peace => !state.EnemiesOf(country).Any(),
            EventConditionKind.War => state.EnemiesOf(country).Any(),
            EventConditionKind.Factories => state.Industry[index].Industry >= condition.Value,
            EventConditionKind.FewFactories => state.Industry[index].Industry <= condition.Value,
            EventConditionKind.GreatPower => state.GreatPowers(order).Contains(index),
            EventConditionKind.Knows => state.Research[index].Knows(condition.Technology),
            EventConditionKind.Occupier => OccupiedBy(state, country).Any(),
            EventConditionKind.Money => state.Economies[index].Money >= condition.Value * GetIncome(state, country),
            EventConditionKind.LittleMoney => state.Economies[index].Money <= condition.Value * GetIncome(state, country),

            EventConditionKind.Dissatisfied => state.Politics[index] is not { } politics || politics.Satisfaction <= condition.Value,
            EventConditionKind.Democracy => state.Politics[index] is not { } politics || politics.Form == GovernmentForm.Democracy,

            // What concerns the partner is asked when there is one.
            _ => true,
        };
    }

    private static bool FitsPartner(GameState state, WorldEventDefinition definition, CountryId country, CountryId partner) =>
        partner != country && state.IsAlive(partner) && !state.IsAtWar(country, partner)
        && definition.Conditions.All(condition => condition.Kind switch
        {
            EventConditionKind.PartnerPeace => !state.EnemiesOf(partner).Any(),
            EventConditionKind.PartnerWar => state.EnemiesOf(partner).Any(),
            EventConditionKind.NotAllied => !state.IsAllied(country, partner),
            EventConditionKind.Allied => state.IsAllied(country, partner),
            _ => true,
        });

    private static bool TryFindPartner(
        GameState state, WorldEventDefinition definition, CountryId country, CountryId? cause, WorldOrder? order, out CountryId? partner)
    {
        partner = null;
        if (definition.Partner == EventPartner.None)
        {
            return true;
        }

        if (definition.Partner == EventPartner.Named)
        {
            partner = definition.PartnerCountry ?? cause;
            return partner is { } named && FitsPartner(state, definition, country, named);
        }

        CountryId[] candidates = definition.Partner switch
        {
            EventPartner.Neighbour => [.. state.FindNeighbours(country, _ => true).Where(other => FitsPartner(state, definition, country, other))],
            EventPartner.GreatPower => [.. state.GreatPowers(order).Order().Select(power => state.World.Countries[power].Id)
                .Where(other => FitsPartner(state, definition, country, other))],
            _ => FindByRelation(state, definition, country, order),
        };
        if (candidates.Length == 0)
        {
            return false;
        }

        partner = candidates[state.Events.Draw(candidates.Length)];
        return true;
    }

    private static CountryId[] FindByRelation(GameState state, WorldEventDefinition definition, CountryId country, WorldOrder? order)
    {
        var board = new RelationBoard(state, order);
        var isFriend = definition.Partner == EventPartner.Friend;
        if (!isFriend && board.RivalOf(country) is { } rival && FitsPartner(state, definition, country, rival))
        {
            return [rival];
        }

        var others = state.World.Countries.Select(other => other.Id)
            .Where(other => FitsPartner(state, definition, country, other))
            .Select(other => (Country: other, Points: board.GetPoints(other, country)))
            .Where(other => isFriend ? other.Points > 0 : other.Points < 0).ToArray();
        return others.Length == 0 ? [] : [(isFriend ? others.MaxBy(other => other.Points) : others.MinBy(other => other.Points)).Country];
    }

    private static bool TryFindPlace(GameState state, WorldEventDefinition definition, CountryId country, out ProvinceId? province)
    {
        province = null;
        if (definition.Place == EventPlace.None)
        {
            return true;
        }

        int[] provinces = definition.Place == EventPlace.Capital
            ? [state.World.IndexOf(state.World.GetCountry(country).CapitalProvince)]
            : [.. Enumerable.Range(0, state.World.Provinces.Count)];
        provinces = [.. provinces.Where(i => state.World.GetOwner(i) == country && state.World.GetController(i) == country
            && (definition.Place != EventPlace.Coast || state.Graph.IsCoastal(i)))];
        if (provinces.Length == 0)
        {
            return false;
        }

        long[] people = [.. provinces.Select(i => 1 + (state.World.GetPopulation(i) / Catalog.Unit))];
        province = state.World.Provinces[provinces[state.Events.DrawByWeight(people)]].Id;
        return true;
    }

    /// <summary>What chance brings to small countries interests the world less. Events with a date are always worth it.</summary>
    private static int GetImportance(GameState state, WorldEventDefinition definition, CountryId country) =>
        definition.Trigger != EventTrigger.Chance || state.GreatPowers(null).Contains(state.World.IndexOf(country))
            ? definition.Importance
            : definition.Importance / 2;

    /// <summary>The numbers of all conquered countries whose capital belongs to a country.</summary>
    private static IEnumerable<int> OccupiedBy(GameState state, CountryId country) =>
        Enumerable.Range(0, state.World.Countries.Count).Where(other =>
            !state.IsAlive(state.World.Countries[other].Id)
            && state.World.GetOwner(state.World.IndexOf(state.World.Countries[other].CapitalProvince)) == country);

    private static void Apply(GameState state, OpenEvent open, EventEffect effect, long income, WorldOrder? order)
    {
        var (country, partner) = (open.Country, effect.Country ?? open.Partner);
        var index = state.World.IndexOf(country);
        var province = open.Province is { } id ? state.World.IndexOf(id) : -1;
        var hasPartner = partner is { } other && other != country && state.IsAlive(other);
        switch (effect.Kind)
        {
            case EventEffectKind.Money:
                state.Economies[index].Money = Math.Max(0, state.Economies[index].Money + (effect.Amount * income));
                break;
            case EventEffectKind.Gift when hasPartner:
                var gift = Math.Min(state.Economies[index].Money, effect.Amount * income);
                state.Economies[index].Money -= gift;
                state.Economies[state.World.IndexOf(partner!.Value)].Money += gift;
                break;
            case EventEffectKind.Population when province >= 0:
                var people = state.World.GetPopulation(province);
                state.World.SetPopulation(province, people + (people / 1000 * effect.Amount));
                state.Industry.Forget();
                break;
            case EventEffectKind.Factories when province >= 0:
                state.SetIndustry(province, Math.Max(0, state.World.GetIndustry(province)
                    + Math.Min(effect.Amount, state.World.GetMaxIndustry(province) - state.World.GetIndustry(province))));
                break;
            case EventEffectKind.Damage when province >= 0:
                state.SetDamage(province, Math.Max(state.World.GetDamage(province), Math.Min(MostDamage, state.World.GetDamage(province) + effect.Amount)));
                break;
            case EventEffectKind.Improvement:
                Improve(state, new TemporaryImprovement(country, effect.Improves!.Value, effect.Amount, After(state, effect.Days), open.Event));
                break;
            case EventEffectKind.Relation when hasPartner:
                state.Memories.Add(new Memory(
                    partner!.Value, country, effect.Amount > 0 ? MemoryKind.Favoured : MemoryKind.Offended, state.Now));
                break;
            case EventEffectKind.Unrest:
                foreach (var conquered in OccupiedBy(state, country))
                {
                    // Independence itself is a matter of the unrest and its garrisons.
                    state.Unrest[conquered] = Math.Clamp(state.Unrest[conquered] + effect.Amount, 0, Unrest.Full - 1);
                }

                break;
            case EventEffectKind.Guarantee when hasPartner:
                DiplomacyRules.Guarantee(state, new GiveGuarantee(country, partner!.Value));
                break;
            case EventEffectKind.War when hasPartner:
                DiplomacyRules.Declare(state, new DeclareWar(country, partner!.Value), order);
                break;
            case EventEffectKind.Satisfaction when state.Politics[index] is { } politics:
                PoliticsRulebook.Please(state, politics, effect.Amount);
                break;
            case EventEffectKind.Government when state.Politics[index] is { } politics:
                PoliticsRulebook.Begin(
                    state, politics, PoliticsRulebook.IndexOf(state.Catalog.Politics!, effect.Party!.Value), effect.Form ?? politics.Form);
                break;
            case EventEffectKind.Event when hasPartner:
                state.Events.Planned.Add(new PlannedEvent(effect.Next!.Value, partner!.Value, country, After(state, effect.Days)));
                break;
        }
    }

    /// <summary>Begins an improvement that ends some day.</summary>
    public static void Improve(GameState state, TemporaryImprovement improvement)
    {
        state.Events.Improvements.Add(improvement);
        state.Research[state.World.IndexOf(improvement.Country)].Adjust(improvement.Kind, improvement.Percent);
        state.Industry.Forget();
    }

    /// <summary>Ends all improvements whose time is over.</summary>
    public static void EndImprovements(GameState state)
    {
        foreach (var improvement in state.Events.Improvements.Where(improvement => improvement.Until <= state.Now).ToArray())
        {
            state.Events.Improvements.Remove(improvement);
            state.Research[state.World.IndexOf(improvement.Country)].Adjust(improvement.Kind, -improvement.Percent);
            state.Industry.Forget();
        }
    }

    private static GameTime After(GameState state, int days) =>
        new(Math.Min(state.Now.HoursSinceStart + ((long)days * HoursPerDay), GameTime.End.HoursSinceStart));
}
