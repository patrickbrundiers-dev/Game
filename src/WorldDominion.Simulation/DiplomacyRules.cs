using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>What wars, peace and treaties bring about. Also carries out the commands that belong to them.</summary>
internal static class DiplomacyRules
{
    private const int HoursPerDay = 24;

    /// <summary>A proposal lapses after this time.</summary>
    private const int OfferDays = 14;

    /// <summary>After a notice, both sides have this long before they can attack each other.</summary>
    private const int NoticeDays = 90;

    /// <summary>After a peace, neither side can attack the other for this long.</summary>
    private const int TruceDays = 365;

    /// <summary>Everyone who would defend a country against an attacker, sorted by ID. Who is bound to both stays out,
    /// and so does everyone who defends the country against somebody else already.</summary>
    public static IEnumerable<CountryId> HelpersOf(GameState state, CountryId target, CountryId attacker) =>
        state.World.Countries.Select(country => country.Id).Where(helper =>
            helper != attacker && helper != target
            && (state.IsAllied(helper, target) || state.Relations.Has(TreatyKind.Guarantee, helper, target))
            && !state.IsAtWar(helper, attacker)
            && !state.EnemiesOf(helper).Any(enemy => state.IsAtWar(enemy, target))
            && !state.Relations.IsBound(helper, attacker));

    /// <summary>Whether a treaty binds a country not to attack another one or somebody who protects it.</summary>
    private static bool IsBound(GameState state, CountryId attacker, CountryId target) =>
        state.Relations.IsBound(attacker, target)
        || (state.Relations.FindDependency(target) is { } dependency
            && (dependency.Overlord == attacker || state.Relations.IsBound(attacker, dependency.Overlord)));

    /// <summary>Every step towards another country that is possible now.</summary>
    public static IEnumerable<GameCommand> OptionsOf(GameState state, CountryId issuer, CountryId target)
    {
        GameCommand[] all =
        [
            .. Enum.GetValues<OfferKind>().Select(kind => new MakeOffer(issuer, target, kind)),
            new GiveGuarantee(issuer, target),
            .. Enum.GetValues<TreatyKind>().Select(kind => new CancelTreaty(issuer, target, kind)),
            new DeclareWar(issuer, target),
        ];
        return all.Where(command => Check(state, command) == CommandResult.Accepted);
    }

    /// <summary>Whether a country could declare war on another one now.</summary>
    public static CommandResult CheckWar(GameState state, CountryId attacker, CountryId target) => Check(state, new DeclareWar(attacker, target));

    public static CommandResult Declare(GameState state, DeclareWar command, WorldOrder? order)
    {
        var (attacker, target) = (command.Issuer, command.Target);
        var check = Check(state, command);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        var helpers = HelpersOf(state, target, attacker).ToArray();
        var reason = new RelationBoard(state, order).GetWorstReason(attacker, target);
        state.Relations.AddWar(attacker, target, state.Now);
        state.Report(new WarDeclared(state.Now, attacker, target, state.PowerOf(attacker), state.PowerOf(target), reason));
        state.Memories.Add(new Memory(target, attacker, MemoryKind.Attacked, state.Now));
        foreach (var helper in helpers)
        {
            state.Relations.AddWar(helper, attacker, state.Now);
            state.Report(new WarJoined(state.Now, helper, target, attacker));
            state.Memories.Add(new Memory(target, helper, MemoryKind.Helped, state.Now));

            // Whoever fights for a country becomes its ally, so that they can use each other's provinces.
            if (!state.IsAllied(helper, target) && !state.IsAtWar(helper, target))
            {
                state.Relations.Remove(TreatyKind.Guarantee, helper, target);
                Sign(state, new Treaty(TreatyKind.Alliance, helper, target, null));
            }
        }

        DependencyRules.FollowOverlords(state);
        return CommandResult.Accepted;
    }

    public static CommandResult Offer(GameState state, MakeOffer command)
    {
        var (from, to, kind) = (command.Issuer, command.Target, command.Kind);
        var check = Check(state, command);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        var offer = new DiplomaticOffer(kind, from, to, After(state, OfferDays), command.Until);
        state.Relations.TryAdd(offer);
        state.Report(new OfferMade(state.Now, offer));
        return CommandResult.Accepted;
    }

    public static CommandResult Answer(GameState state, AnswerOffer command)
    {
        if (state.Relations.FindOffer(command.Kind, command.From, command.Issuer) is not { } offer)
        {
            return CommandResult.NoSuchOffer;
        }

        // The situation can have changed since the proposal.
        var check = command.Accept ? CheckOffer(state, offer.From, offer.To, offer.Kind) : CommandResult.Accepted;
        state.Relations.Remove(offer);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        if (!command.Accept)
        {
            state.Report(new OfferDeclined(state.Now, offer));
            return CommandResult.Accepted;
        }

        switch (offer.Kind)
        {
            case OfferKind.Alliance:
                state.Relations.Remove(TreatyKind.NonAggression, offer.From, offer.To);
                state.Relations.Remove(TreatyKind.Guarantee, offer.From, offer.To);
                state.Relations.Remove(TreatyKind.Guarantee, offer.To, offer.From);
                Sign(state, new Treaty(TreatyKind.Alliance, offer.From, offer.To, offer.Until));
                break;
            case OfferKind.NonAggression:
                Sign(state, new Treaty(TreatyKind.NonAggression, offer.From, offer.To, offer.Until));
                break;
            default:
                MakePeace(state, offer.From, offer.To, offer.Kind);
                break;
        }

        return CommandResult.Accepted;
    }

    public static CommandResult Guarantee(GameState state, GiveGuarantee command)
    {
        var check = Check(state, command);
        if (check == CommandResult.Accepted)
        {
            Sign(state, new Treaty(TreatyKind.Guarantee, command.Issuer, command.Target, null));
        }

        return check;
    }

    public static CommandResult Cancel(GameState state, CancelTreaty command)
    {
        var (by, partner, kind) = (command.Issuer, command.Partner, command.Kind);
        var check = Check(state, command);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        End(state, kind, by, partner);
        if (kind != TreatyKind.Guarantee)
        {
            state.Relations.Remove(TreatyKind.NonAggression, by, partner);
            Add(state, new Treaty(TreatyKind.NonAggression, by, partner, After(state, NoticeDays)));
            state.Memories.Add(new Memory(partner, by, MemoryKind.BrokenTreaty, state.Now));
        }

        state.Report(new TreatyCancelled(state.Now, kind, by, partner));
        return CommandResult.Accepted;
    }

    /// <summary>Ends a treaty and draws the consequences.</summary>
    public static void End(GameState state, TreatyKind kind, CountryId first, CountryId second)
    {
        if (state.Relations.Remove(kind, first, second) && kind == TreatyKind.Alliance)
        {
            state.ForgetAllSupply();
            Settlement.SendTroopsHome(state);
        }
    }

    /// <summary>Binds two countries that have no treaty yet to keep the peace for some time.</summary>
    public static void PromisePeace(GameState state, CountryId a, CountryId b, int days) =>
        Add(state, new Treaty(TreatyKind.NonAggression, a, b, After(state, days)));

    /// <summary>Ends the war between two countries and all who depend on them.</summary>
    private static void MakePeace(GameState state, CountryId a, CountryId b, OfferKind terms)
    {
        CountryId[] first = [a, .. SubjectsOf(a)], second = [b, .. SubjectsOf(b)];
        foreach (var (one, other) in first.SelectMany(one => second.Select(other => (one, other))))
        {
            if (state.IsAtWar(one, other))
            {
                EndWar(state, one, other, terms);
            }
        }

        IEnumerable<CountryId> SubjectsOf(CountryId overlord) => state.Relations.Dependencies
            .Where(dependency => dependency.Overlord == overlord).Select(dependency => dependency.Subject).ToArray();
    }

    private static void EndWar(GameState state, CountryId a, CountryId b, OfferKind terms)
    {
        if (terms == OfferKind.ConquestPeace)
        {
            for (var province = 0; province < state.World.Provinces.Count; province++)
            {
                var (owner, controller) = (state.World.GetOwner(province), state.World.GetController(province));
                if (((owner, controller) == (a, b) || (owner, controller) == (b, a))
                    && state.World.Provinces[province].Id != state.World.GetCountry(owner).CapitalProvince)
                {
                    state.SetOwner(province, controller);
                }
            }
        }

        state.Relations.EndWar(a, b);
        Add(state, new Treaty(TreatyKind.NonAggression, a, b, After(state, TruceDays)));
        state.Memories.Add(new Memory(a, b, MemoryKind.Fought, state.Now));
        state.Memories.Add(new Memory(b, a, MemoryKind.Fought, state.Now));
        Settlement.Settle(state);
        state.Report(new PeaceMade(state.Now, a, b, terms));
    }

    private static CommandResult Check(GameState state, GameCommand command) => command switch
    {
        DeclareWar { Issuer: var issuer } when state.Relations.FindDependency(issuer) is not null => CommandResult.Dependent,
        GiveGuarantee { Issuer: var issuer } when state.Relations.FindDependency(issuer) is not null => CommandResult.Dependent,
        DeclareWar declare => PeaceRules.IsDisarmed(state, declare.Issuer) ? CommandResult.Disarmed : CheckNewRelation(
            state, declare.Issuer, declare.Target, () => IsBound(state, declare.Issuer, declare.Target)),
        GiveGuarantee guarantee => CheckNewRelation(state, guarantee.Issuer, guarantee.Target, () =>
            state.IsAllied(guarantee.Issuer, guarantee.Target)
            || state.Relations.Has(TreatyKind.Guarantee, guarantee.Issuer, guarantee.Target)),
        MakeOffer offer => CheckPartner(state, offer.Issuer, offer.Target) is var result and not CommandResult.Accepted
            ? result
            : state.Relations.FindOffer(offer.Kind, offer.Issuer, offer.Target) is not null
                ? CommandResult.AlreadyOffered
                : CheckOffer(state, offer.Issuer, offer.Target, offer.Kind),
        CancelTreaty cancel => CheckCancel(state, cancel),
        _ => throw new ArgumentException($"{command} has nothing to do with diplomacy.", nameof(command)),
    };

    private static CommandResult CheckNewRelation(GameState state, CountryId from, CountryId to, Func<bool> isForbidden)
    {
        var check = CheckPartner(state, from, to);
        return check != CommandResult.Accepted ? check
            : state.IsAtWar(from, to) ? CommandResult.AlreadyAtWar
            : isForbidden() ? CommandResult.TreatyInForce
            : CommandResult.Accepted;
    }

    private static CommandResult CheckCancel(GameState state, CancelTreaty command)
    {
        var (by, partner, kind) = (command.Issuer, command.Partner, command.Kind);
        if (!state.World.Exists(partner) || !state.Relations.Has(kind, by, partner))
        {
            return CommandResult.NoSuchTreaty;
        }

        if (kind == TreatyKind.Alliance
            && (state.Relations.FindDependency(by)?.Overlord == partner || state.Relations.FindDependency(partner)?.Overlord == by))
        {
            return CommandResult.Dependent;
        }

        if (kind == TreatyKind.Alliance && (state.EnemiesOf(by).Any() || state.EnemiesOf(partner).Any()))
        {
            return CommandResult.PartnerAtWar;
        }

        // It can end soon anyway, for example because notice was given before.
        var pair = Diplomacy.Pair(by, partner);
        return kind == TreatyKind.NonAggression
            && state.Relations.Treaties.First(treaty => treaty.Kind == kind && (treaty.First, treaty.Second) == pair).Until
                <= After(state, NoticeDays)
            ? CommandResult.NoSuchTreaty
            : CommandResult.Accepted;
    }

    private static CommandResult CheckPartner(GameState state, CountryId issuer, CountryId target) =>
        issuer != target && state.World.Exists(target) && state.IsAlive(target) && state.IsAlive(issuer)
            ? CommandResult.Accepted
            : CommandResult.InvalidCountry;

    private static CommandResult CheckOffer(GameState state, CountryId from, CountryId to, OfferKind kind)
    {
        var atWar = state.IsAtWar(from, to);
        if (kind is OfferKind.StatusQuoPeace or OfferKind.ConquestPeace)
        {
            // Peace is made by those on whom others depend, and it holds for all of them.
            return !atWar ? CommandResult.NotAtWar
                : DependencyRules.IsBoundTo(state, from, to) || DependencyRules.IsBoundTo(state, to, from) ? CommandResult.Dependent
                : CommandResult.Accepted;
        }

        if (atWar)
        {
            return CommandResult.AlreadyAtWar;
        }

        if (state.Relations.FindDependency(from) is not null || state.Relations.FindDependency(to) is not null)
        {
            return CommandResult.Dependent;
        }

        return state.IsAllied(from, to) || (kind == OfferKind.NonAggression && state.Relations.Has(TreatyKind.NonAggression, from, to))
            ? CommandResult.TreatyInForce
            : CommandResult.Accepted;
    }

    private static void Sign(GameState state, Treaty treaty) => state.Report(new TreatySigned(state.Now, Add(state, treaty)));

    private static Treaty Add(GameState state, Treaty treaty)
    {
        treaty = Diplomacy.Normalize(treaty);
        if (!state.Relations.TryAdd(treaty))
        {
            throw new InvalidOperationException($"{treaty} exists already.");
        }

        if (treaty.Kind == TreatyKind.Alliance)
        {
            state.ForgetAllSupply();
        }

        return treaty;
    }

    private static GameTime After(GameState state, int days) =>
        new(Math.Min(state.Now.HoursSinceStart + (days * HoursPerDay), GameTime.End.HoursSinceStart));
}
