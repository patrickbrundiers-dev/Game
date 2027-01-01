using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>What allies can ask each other for and what their consent brings about.</summary>
internal static class WishRules
{
    private const int HoursPerDay = 24;

    /// <summary>The ally has this long to answer.</summary>
    private const int AnswerDays = 14;

    /// <summary>After a refusal nobody asks for the same again for so many days, and after a fulfilled building wish for so many.</summary>
    private const int RefusalDays = 60;
    private const int BuildingDays = 180;

    /// <summary>Arms are promised for this long.</summary>
    private const int ArmsDays = 365;

    /// <summary>So many days after the day of the landing the agreement ends, whatever has come of it.</summary>
    public const int LandingGraceDays = 14;

    /// <summary>Whoever calls off a landing later than this many days before it lets the partner down.</summary>
    private const int CallOffDays = 10;

    public static CommandResult Check(GameState state, GameCommand command, WorldOrder? order) => command switch
    {
        MakeWish wish => CheckWish(state, wish, order),
        AnswerWish answer => state.Wishes.Find(answer.From, answer.Issuer, answer.Kind) is not { State: WishState.Pending } wish ? CommandResult.NoSuchWish
            : answer.Accept ? CheckContent(state, wish.From, wish.To, wish.Kind, wish.Province, wish.Percent, order) : CommandResult.Accepted,
        CallOffLanding call => FindLanding(state, call) is null ? CommandResult.NoSuchWish : CommandResult.Accepted,
        _ => throw new ArgumentException($"{command} has nothing to do with wishes.", nameof(command)),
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
            case MakeWish make:
                var made = new AllyWish(make.Issuer, make.Target, make.Kind, WishState.Pending, After(state, AnswerDays), make.Province, make.Percent);
                state.Wishes.Set(made);
                state.Report(new WishMade(state.Now, made));
                break;
            case AnswerWish answer:
                Answer(state, state.Wishes.Find(answer.From, answer.Issuer, answer.Kind)!.Value, answer);
                break;
            case CallOffLanding call:
                CallOff(state, FindLanding(state, call)!.Value, call.Issuer);
                break;
        }

        return CommandResult.Accepted;
    }

    /// <summary>A wish that nobody has answered counts as declined, so that nobody asks again the next day.</summary>
    public static void Lapse(GameState state, AllyWish wish)
    {
        state.Wishes.Set(wish with { State = WishState.Declined, Until = After(state, RefusalDays) });
        state.Report(new WishEnded(state.Now, wish, WishEnd.Lapsed));
    }

    /// <summary>Ends an agreement that one side did not keep.</summary>
    public static void Break(GameState state, AllyWish wish, CountryId by)
    {
        var other = by == wish.From ? wish.To : wish.From;
        state.Memories.Add(new Memory(other, by, MemoryKind.Offended, state.Now));
        End(state, wish, WishEnd.Broken, by);
    }

    /// <summary>Takes a wish out of the books. Arms that were promised are no longer made.</summary>
    public static void End(GameState state, AllyWish wish, WishEnd end, CountryId? by = null)
    {
        state.Wishes.Remove(wish);
        if (wish is { Kind: WishKind.Arms, State: WishState.Granted } && end != WishEnd.Broken && state.Relations.FindSupport(wish.To, wish.From) is { } support)
        {
            state.Relations.Set(support with { ArmsPercent = Math.Max(0, support.ArmsPercent - wish.Percent) });
        }

        state.Report(new WishEnded(state.Now, wish, end, by));
    }

    /// <summary>The strongest type of a kind that a country can raise. Whatever has a successor is out of date.</summary>
    public static UnitTypeDefinition? FindType(GameState state, CountryId country, WishKind kind)
    {
        var lacksFuel = state.Economies[state.World.IndexOf(country)].LacksFuel;
        return state.Catalog.UnitTypes.Values
            .Where(type => (kind == WishKind.Squadron ? type.IsNaval : kind == WishKind.Wing ? type.IsAir : type.IsLand)
                && state.CanRaise(country, type) && PeaceRules.Allows(state, country, type)
                && !(lacksFuel && type.DailyNeeds.Count > 0)
                && !(type.Successor is { } next && state.CanRaise(country, state.Catalog.UnitTypes[next])))
            .OrderByDescending(type => type.Attack + type.Defense).ThenBy(type => type.Id)
            .FirstOrDefault();
    }

    private static AllyWish? FindLanding(GameState state, CallOffLanding call) =>
        state.Wishes.FindLanding(call.Issuer) is { } wish && (wish.From == call.Partner || wish.To == call.Partner) ? wish : null;

    private static CommandResult CheckWish(GameState state, MakeWish command, WorldOrder? order)
    {
        var (from, to) = (command.Issuer, command.Target);
        return from == to || !state.World.Exists(to) || !state.IsAlive(from) || !state.IsAlive(to) || !Enum.IsDefined(command.Kind) ? CommandResult.InvalidCountry
            : !state.IsAllied(from, to) ? CommandResult.NotAllied
            : state.Wishes.Find(from, to, command.Kind) is not null ? CommandResult.AskedRecently
            : CheckContent(state, from, to, command.Kind, command.Province, command.Percent, order);
    }

    /// <summary>Whether the ally could fulfil a wish at all. What it thinks of it is its own business.</summary>
    private static CommandResult CheckContent(
        GameState state, CountryId from, CountryId to, WishKind kind, ProvinceId? province, int percent, WorldOrder? order)
    {
        if (!state.IsAllied(from, to))
        {
            return CommandResult.NotAllied;
        }

        if (kind == WishKind.Arms)
        {
            return percent <= 0 ? CommandResult.InvalidValue : SupportRules.Check(state, AddArms(state, from, to, percent), order);
        }

        if (kind is WishKind.Division or WishKind.Squadron or WishKind.Wing)
        {
            return FindType(state, to, kind) is null ? CommandResult.NotResearched
                : !PeaceRules.AllowsMore(state, to) ? CommandResult.Disarmed
                : kind == WishKind.Squadron && state.FindShipyard(to) is null ? CommandResult.NoHarbour
                : state.Economies[state.World.IndexOf(to)].Queue.Count >= EconomySystem.QueueLimit ? CommandResult.QueueFull
                : CommandResult.Accepted;
        }

        if (province is not { } id || !state.World.TryGetIndex(id, out var place))
        {
            return CommandResult.UnknownProvince;
        }

        return kind switch
        {
            WishKind.Fortification => CommandHandler.CheckFortification(state, to, place),
            WishKind.Factory => CommandHandler.CheckSite(state, to, place),
            _ => !state.Graph.GetSeas(place).Any() ? CommandResult.NoAccess
                : state.FindShipyard(from) is null || state.FindShipyard(to) is null ? CommandResult.NoHarbour
                : !state.IsAtWar(from, state.World.GetController(place)) || !state.IsAtWar(to, state.World.GetController(place)) ? CommandResult.NotAtWar
                : state.Wishes.FindLanding(from) is not null || state.Wishes.FindLanding(to) is not null ? CommandResult.AskedRecently
                : CommandResult.Accepted,
        };
    }

    private static SetSupport AddArms(GameState state, CountryId from, CountryId to, int percent)
    {
        var support = state.Relations.FindSupport(to, from);
        return new SetSupport(to, from, support?.MoneyPercent ?? 0, (support?.ArmsPercent ?? 0) + percent);
    }

    private static void Answer(GameState state, AllyWish wish, AnswerWish answer)
    {
        if (!answer.Accept)
        {
            var declined = wish with { State = WishState.Declined, Until = After(state, RefusalDays) };
            state.Wishes.Set(declined);
            state.Report(new WishAnswered(state.Now, declined, answer.Reason));
            return;
        }

        var economy = state.Economies[state.World.IndexOf(wish.To)];
        var granted = wish with { State = WishState.Granted, Until = After(state, BuildingDays) };
        switch (wish.Kind)
        {
            case WishKind.Arms:
                var support = AddArms(state, wish.From, wish.To, wish.Percent);
                state.Relations.Set((state.Relations.FindSupport(wish.To, wish.From) ?? new ForeignSupport(wish.To, wish.From, state.Now, 0, 0))
                    with
                { ArmsPercent = support.ArmsPercent });
                granted = granted with { Until = After(state, ArmsDays) };
                break;
            case WishKind.Landing:
                granted = granted with { Start = After(state, AllyWish.LandingDays), Until = After(state, AllyWish.LandingDays + LandingGraceDays) };
                break;
            case WishKind.Fortification or WishKind.Factory:
                economy.Construction.Insert(0, new ConstructionItem(wish.Province!.Value, 0, wish.Kind == WishKind.Fortification));
                break;
            default:
                economy.Queue.Insert(0, new ProductionItem(FindType(state, wish.To, wish.Kind)!.Id, 0));
                break;
        }

        state.Wishes.Set(granted);
        state.Memories.Add(new Memory(wish.From, wish.To, MemoryKind.Favoured, state.Now));
        state.Report(new WishAnswered(state.Now, granted, null));
    }

    private static void CallOff(GameState state, AllyWish wish, CountryId by)
    {
        if (wish.Start!.Value.HoursSinceStart - state.Now.HoursSinceStart < CallOffDays * HoursPerDay)
        {
            state.Memories.Add(new Memory(by == wish.From ? wish.To : wish.From, by, MemoryKind.Offended, state.Now));
        }

        End(state, wish, WishEnd.CalledOff, by);
    }

    private static GameTime After(GameState state, int days) =>
        new(Math.Min(state.Now.HoursSinceStart + (days * HoursPerDay), GameTime.End.HoursSinceStart));
}
