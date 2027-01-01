using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Who can help one side in a war of others or a movement for independence, what it costs and what it brings.</summary>
internal static class SupportRules
{
    /// <summary>Points of tension per month: for every percent of the taxes, of the work, and for every division of volunteers.</summary>
    private const int MoneyTension = 1;
    private const int ArmsTension = 2;
    private const int VolunteerTension = 25;

    /// <summary>The other side calms down by so many points per month if nothing is sent any more.</summary>
    private const int Calming = 20;

    /// <summary>One division in this many can go abroad as volunteers, within these limits.</summary>
    private const int DivisionsPerVolunteer = 8;
    private const int MostVolunteers = 6;

    /// <summary>What a movement needs for one more point of unrest per month: work or money of so many thousandths per day for every
    /// division that a full garrison would have.</summary>
    private const long CostPerPoint = 40;

    /// <summary>However much is sent, a movement grows by no more than this per month.</summary>
    private const int MostUnrest = 8;

    /// <summary>Everyone against whom a support goes: the enemies of a country, or the ruler of a movement. Sorted by ID.</summary>
    public static CountryId[] FindOpponents(GameState state, CountryId recipient) => state.IsAlive(recipient)
        ? [.. state.EnemiesOf(recipient)]
        : [state.World.GetOwner(state.World.IndexOf(state.World.GetCountry(recipient).CapitalProvince))];

    /// <summary>Whether there is still a war or a movement, and the supporter still stands outside of it.</summary>
    public static bool IsNeeded(GameState state, ForeignSupport support)
    {
        if (state.IsAtWar(support.Supporter, support.Recipient) || !state.IsAlive(support.Supporter))
        {
            return false;
        }

        // Allies can arm each other in peace and in a common war. Volunteers come home before they fight for their own country.
        if (IsForAlly(state, support) && !VolunteersOf(state, support.Supporter, support.Recipient).Any())
        {
            return true;
        }

        if (state.EnemiesOf(support.Recipient).Any())
        {
            // Whoever joins the war is an ally from then on and leads its troops itself.
            return !state.EnemiesOf(support.Recipient).Any(enemy => state.IsAtWar(enemy, support.Supporter));
        }

        return !state.IsAlive(support.Recipient) && !VolunteersOf(state, support.Supporter, support.Recipient).Any()
            && FindOpponents(state, support.Recipient)[0] is var ruler
            && ruler != support.Supporter && !state.IsAtWar(ruler, support.Supporter);
    }

    /// <summary>Whether a support goes to an ally that exists.</summary>
    private static bool IsForAlly(GameState state, ForeignSupport support) =>
        state.IsAllied(support.Supporter, support.Recipient) && state.IsAlive(support.Recipient);

    /// <summary>Whether a support goes against somebody with whom the supporter is not at war itself.</summary>
    private static bool IsProvoking(GameState state, ForeignSupport support) => !IsForAlly(state, support)
        || state.EnemiesOf(support.Recipient).Any(enemy => !state.IsAtWar(enemy, support.Supporter));

    /// <summary>Whether the people of a country that does not exist want it back, or for the first time.</summary>
    private static bool HasMovement(GameState state, int country, WorldOrder? order) => order is not null
        && state.Now >= (state.World.IsColony(country) ? state.World.Colonies[country]!.From : order.From)
        && UnrestSystem.GetNeeded(state, country).Needed > 0;

    public static CommandResult Check(GameState state, GameCommand command, WorldOrder? order) => command switch
    {
        SetSupport support => CheckSupport(state, support, order),
        SendVolunteers volunteers => CheckVolunteers(state, volunteers, order),
        RecallVolunteers recall => VolunteersOf(state, recall.Issuer, recall.Recipient).Any() ? CommandResult.Accepted : CommandResult.NoSuchSupport,
        _ => throw new ArgumentException($"{command} has nothing to do with support.", nameof(command)),
    };

    public static CommandResult Execute(GameState state, GameCommand command, WorldOrder? order)
    {
        var check = Check(state, command, order);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        switch (command)
        {
            case SetSupport support:
                state.Relations.Set(Find(support.Recipient) with { MoneyPercent = support.MoneyPercent, ArmsPercent = support.ArmsPercent });
                break;
            case SendVolunteers volunteers:
                state.Relations.Set(Find(volunteers.Recipient));
                state.Transfer(
                    state.FindDivision(volunteers.Division)!, volunteers.Recipient, volunteers.Issuer, FindPlace(state, volunteers.Recipient, volunteers.Division)!.Value);
                CommandHandler.RemoveEmptyGroups(state);
                break;
            case RecallVolunteers recall:
                BringHome(state, recall.Issuer, recall.Recipient);
                break;
        }

        return CommandResult.Accepted;

        ForeignSupport Find(CountryId recipient) =>
            state.Relations.FindSupport(command.Issuer, recipient) ?? new ForeignSupport(command.Issuer, recipient, state.Now, 0, 0);
    }

    /// <summary>Ends a support and brings the volunteers home.</summary>
    public static void End(GameState state, ForeignSupport support)
    {
        var volunteers = BringHome(state, support.Supporter, support.Recipient);
        if (state.IsAlive(support.Recipient) && !state.IsAtWar(support.Supporter, support.Recipient) && (support.Money > 0 || support.Arms > 0))
        {
            state.Memories.Add(new Memory(support.Recipient, support.Supporter, MemoryKind.Favoured, state.Now));
        }

        state.Relations.Remove(support);
        state.Report(new SupportEnded(state.Now, support, volunteers));
    }

    /// <summary>Ends everything that a country that gives up sends or gets.</summary>
    public static void Forget(GameState state, CountryId loser)
    {
        foreach (var support in state.Relations.Supports.Where(support => support.Supporter == loser || support.Recipient == loser).ToArray())
        {
            End(state, support);
        }
    }

    /// <summary>The volunteers of a country in the army of another one, sorted by number.</summary>
    public static IEnumerable<Division> VolunteersOf(GameState state, CountryId supporter, CountryId recipient) =>
        state.ArmyOf(recipient).Where(division => division.Origin == supporter);

    /// <summary>How many more divisions a country can send.</summary>
    public static int GetFreeVolunteers(GameState state, CountryId country)
    {
        var abroad = state.Relations.Supports.Where(support => support.Supporter == country)
            .Sum(support => VolunteersOf(state, country, support.Recipient).Count());
        var all = state.TroopsOf(country).Count() + abroad;
        return Math.Max(0, Math.Min(MostVolunteers, all / DivisionsPerVolunteer) - abroad);
    }

    /// <summary>How the tension of a support changes per month.</summary>
    public static int GetTension(GameState state, ForeignSupport support)
    {
        var growth = (support.MoneyPercent * MoneyTension) + (support.ArmsPercent * ArmsTension)
            + (VolunteersOf(state, support.Supporter, support.Recipient).Count() * VolunteerTension);
        return growth <= 0 ? -Calming : IsProvoking(state, support) ? growth : 0;
    }

    /// <summary>Points of unrest per month that the people of a colony or a conquered country gain through help from abroad.</summary>
    /// <param name="state">The state.</param>
    /// <param name="country">The number of the country.</param>
    /// <param name="needed">The divisions of a full garrison there.</param>
    public static int GetUnrest(GameState state, int country, int needed)
    {
        var value = 0L;
        var id = state.World.Countries[country].Id;
        foreach (var support in state.Relations.Supports)
        {
            value += support.Recipient == id ? GetValue(state, support) : 0;
        }

        return (int)Math.Min(MostUnrest, value / (CostPerPoint * Math.Max(1, needed)));
    }

    /// <summary>Money and work that a support costs per day, as long as the supporter can afford it.</summary>
    private static long GetValue(GameState state, ForeignSupport support)
    {
        var index = state.World.IndexOf(support.Supporter);
        var (output, economy) = (state.Industry[index].Output, state.Economies[index]);
        return (economy.Money > 0 ? EconomySystem.GetIncome(output, economy.Mode) * support.MoneyPercent / 100 : 0)
            + (output * EconomySystem.StatePercent(economy.Mode) / 100 * support.ArmsPercent / 100);
    }

    /// <summary>Sends the money of the day. The supporter's own soldiers get theirs first.</summary>
    public static void SendMoney(GameState state)
    {
        foreach (var support in state.Relations.Supports.Where(support => support.MoneyPercent > 0).ToArray())
        {
            var (from, to) = (state.Economies[state.World.IndexOf(support.Supporter)], state.Economies[state.World.IndexOf(support.Recipient)]);
            var left = Math.Max(0, from.Money - EconomySystem.GetPay(state.ArmyOf(support.Supporter)));
            var amount = Math.Min(left, from.Budget.Taxes * support.MoneyPercent / 100);
            from.Money -= amount;
            from.Budget = from.Budget with { Support = from.Budget.Support - amount };
            state.Relations.Set(support with { Money = support.Money + amount });

            // A movement has no treasury. What it gets is spent on leaflets and hiding places.
            if (state.IsAlive(support.Recipient))
            {
                to.Money += amount;
                to.Budget = to.Budget with { Support = to.Budget.Support + amount };
            }
        }
    }

    public static SupportInfo Describe(GameState state, ForeignSupport support)
    {
        var country = state.World.IndexOf(support.Recipient);
        return new SupportInfo(
            support,
            FindOpponents(state, support.Recipient),
            VolunteersOf(state, support.Supporter, support.Recipient).Count(),
            GetTension(state, support),
            state.IsAlive(support.Recipient) ? 0
                : (int)Math.Min(MostUnrest, GetValue(state, support) / (CostPerPoint * Math.Max(1, UnrestSystem.GetNeeded(state, country).Needed))));
    }

    private static CommandResult CheckSupport(GameState state, SetSupport command, WorldOrder? order)
    {
        if (command.MoneyPercent is < 0 or > ForeignSupport.MostPercent || command.ArmsPercent is < 0 or > ForeignSupport.MostPercent)
        {
            return CommandResult.InvalidValue;
        }

        if (command is { MoneyPercent: 0, ArmsPercent: 0 })
        {
            return state.Relations.FindSupport(command.Issuer, command.Recipient) is null ? CommandResult.NoSuchSupport : CommandResult.Accepted;
        }

        var check = CheckRecipient(state, command.Issuer, command.Recipient, order);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        var (money, arms) = (command.MoneyPercent, command.ArmsPercent);
        foreach (var other in state.Relations.Supports.Where(other => other.Supporter == command.Issuer && other.Recipient != command.Recipient))
        {
            money += other.MoneyPercent;
            arms += other.ArmsPercent;
        }

        return Math.Max(money, arms) > ForeignSupport.MostTotalPercent ? CommandResult.TooMuchSupport : CommandResult.Accepted;
    }

    private static CommandResult CheckRecipient(GameState state, CountryId issuer, CountryId recipient, WorldOrder? order, bool isForVolunteers = false)
    {
        if (issuer == recipient || !state.World.Exists(recipient) || !state.IsAlive(issuer))
        {
            return CommandResult.InvalidCountry;
        }

        var opponents = state.IsAlive(recipient) ? FindOpponents(state, recipient) : [];
        if (!isForVolunteers && state.IsAlive(recipient) && state.IsAllied(issuer, recipient))
        {
            return opponents.Any(opponent => state.IsAllied(issuer, opponent)) ? CommandResult.TreatyInForce : CommandResult.Accepted;
        }

        if (state.Relations.FindDependency(issuer) is not null)
        {
            return CommandResult.Dependent;
        }

        if (state.IsAlive(recipient) ? !state.EnemiesOf(recipient).Any() : !HasMovement(state, state.World.IndexOf(recipient), order))
        {
            return CommandResult.NotAtWar;
        }

        opponents = FindOpponents(state, recipient);
        return opponents.Contains(issuer) || state.IsAtWar(issuer, recipient) || opponents.Any(opponent => state.IsAtWar(issuer, opponent))
                ? CommandResult.AlreadyAtWar
            : opponents.Any(opponent => state.IsAllied(issuer, opponent)) ? CommandResult.TreatyInForce
            : CommandResult.Accepted;
    }

    private static CommandResult CheckVolunteers(GameState state, SendVolunteers command, WorldOrder? order)
    {
        if (state.FindDivision(command.Division) is not { } division || division.Owner != command.Issuer || division.Origin is not null)
        {
            return CommandResult.NotYourDivision;
        }

        var check = CheckRecipient(state, command.Issuer, command.Recipient, order, isForVolunteers: true);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        return !state.IsAlive(command.Recipient) ? CommandResult.NotAtWar
            : state.EnemiesOf(command.Issuer).Any() ? CommandResult.OwnWar
            : division.Type.IsNaval || state.Graph.IsSea(division.Location) || division.Path.Count > 0 || division.IsRetreating
                || division.Strength < DivisionCondition.Full / 2 || state.World.GetController(division.Location) != command.Issuer
                ? CommandResult.NotReady
            : GetFreeVolunteers(state, command.Issuer) == 0 ? CommandResult.TooManyVolunteers
            : FindPlace(state, command.Recipient, command.Division) is null ? CommandResult.NoAirfield
            : CommandResult.Accepted;
    }

    /// <summary>Where a division arrives in another country, or in its own.</summary>
    private static int? FindPlace(GameState state, CountryId country, DivisionId division) => state.FindDivision(division)!.Type.IsAir
        ? state.FindAirfield(country)
        : state.FindDepot(state.World.GetCountry(country));

    /// <returns>The divisions that came home.</returns>
    private static int BringHome(GameState state, CountryId supporter, CountryId recipient)
    {
        var count = 0;
        foreach (var division in VolunteersOf(state, supporter, recipient).ToArray())
        {
            // If all airfields are full, the wing waits in the capital until there is room.
            if ((FindPlace(state, supporter, division.Id) ?? state.FindDepot(state.World.GetCountry(supporter))) is { } place)
            {
                state.Transfer(division, supporter, null, place);
                count++;
            }
            else
            {
                division.Settle();
            }
        }

        CommandHandler.RemoveEmptyGroups(state);
        return count;
    }
}
