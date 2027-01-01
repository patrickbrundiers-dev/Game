using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Checks and carries out commands. A rejected command changes nothing.</summary>
internal static class CommandHandler
{
    public static CommandResult Execute(GameState state, GameCommand command, WorldOrder? worldOrder) => command switch
    {
        MoveDivision move => Move(state, move),
        StopDivision stop => Stop(state, stop),
        SetAirMission mission => SetMission(state, mission),
        DeclareWar declare => DiplomacyRules.Declare(state, declare, worldOrder),
        MakeOffer offer => DiplomacyRules.Offer(state, offer),
        AnswerOffer answer => DiplomacyRules.Answer(state, answer),
        GiveGuarantee guarantee => DiplomacyRules.Guarantee(state, guarantee),
        CancelTreaty cancel => DiplomacyRules.Cancel(state, cancel),
        SettlePeace peace => PeaceRules.Settle(state, peace),
        ReleaseCountry or ReleaseSubject or BreakFree => DependencyRules.Execute(state, command),
        SetSupport or SendVolunteers or RecallVolunteers => SupportRules.Execute(state, command, worldOrder),
        SetNuclearProgram or SetRetaliation or ScrapWarheads or LaunchNuclearStrike => NuclearRules.Execute(state, command, worldOrder),
        MakeWish or AnswerWish or CallOffLanding => WishRules.Execute(state, command, worldOrder),
        DecideEvent decide => EventRulebook.Decide(state, decide, worldOrder),
        ProduceDivision produce => Produce(state, produce),
        CancelProduction cancel => Cancel(state, cancel),
        SetEconomyMode mode => SetMode(state, mode),
        BuildFactory build => Build(state, build),
        BuildFortification build => Build(state, build),
        CancelConstruction cancel => Cancel(state, cancel),
        SetConstructionShare share => SetShare(state, share),
        SetModernisationShare share => SetShare(state, share),
        SetSpending spending => SetSpending(state, spending),
        Borrow borrow => FinanceSystem.Borrow(state, borrow),
        RepayDebt repay => FinanceSystem.Repay(state, repay),
        SetAutomaticLoans automatic => FinanceSystem.SetAutomatic(state, automatic),
        SetCrisisPolicy policy => FinanceSystem.SetPolicy(state, policy),
        DeclareBankruptcy bankruptcy => FinanceSystem.Declare(state, bankruptcy),
        SetDomesticPolicy policy => PoliticsRulebook.SetPolicy(state, policy),
        CallElection election => PoliticsRulebook.Call(state, election),
        ChangeGovernmentForm form => PoliticsRulebook.Change(state, form),
        QueueResearch queue => Queue(state, queue),
        CancelResearch cancel => Cancel(state, cancel),
        SetAutomaticResearch automatic => SetAutomatic(state, automatic),
        SetTrade trade => Trade(state, trade),
        CreateArmyGroup create => Create(state, create),
        AssignToArmyGroup assign => Assign(state, assign),
        SetArmyGroupOrder order => SetOrder(state, order),
        _ => throw new ArgumentException($"Unknown command {command}.", nameof(command)),
    };

    private static CommandResult Move(GameState state, MoveDivision command)
    {
        var check = CheckOwn(state, command.Issuer, command.Division, out var division);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        if (!state.TryGetIndex(command.Target, out var target))
        {
            return CommandResult.UnknownProvince;
        }

        if (!state.MayEnter(command.Issuer, target))
        {
            return CommandResult.NoAccess;
        }

        var result = state.TryOrder(division, target);
        if (result == CommandResult.Accepted)
        {
            Leave(state, division);
        }

        return result;
    }

    private static CommandResult Stop(GameState state, StopDivision command)
    {
        var check = CheckOwn(state, command.Issuer, command.Division, out var division);
        if (check == CommandResult.Accepted && state.IsAtSea(division))
        {
            return CommandResult.AtSea;
        }

        if (check == CommandResult.Accepted)
        {
            GameState.Stop(division);
            Leave(state, division);
        }

        return check;
    }

    private static CommandResult SetMission(GameState state, SetAirMission command)
    {
        var check = CheckOwn(state, command.Issuer, command.Division, out var wing);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        if (!wing.Type.IsAir || !Enum.IsDefined(command.Mission))
        {
            return CommandResult.InvalidValue;
        }

        wing.Mission = command.Mission;
        return CommandResult.Accepted;
    }

    private static CommandResult Produce(GameState state, ProduceDivision command)
    {
        if (!state.Catalog.UnitTypes.TryGetValue(command.Type, out var type))
        {
            return CommandResult.UnknownUnitType;
        }

        if (!state.CanRaise(command.Issuer, type))
        {
            return CommandResult.NotResearched;
        }

        if (!PeaceRules.Allows(state, command.Issuer, type) || !PeaceRules.AllowsMore(state, command.Issuer))
        {
            return CommandResult.Disarmed;
        }

        if (type.IsNaval && state.FindShipyard(command.Issuer) is null)
        {
            return CommandResult.NoHarbour;
        }

        var queue = EconomyOf(state, command).Queue;
        if (queue.Count >= EconomySystem.QueueLimit)
        {
            return CommandResult.QueueFull;
        }

        queue.Add(new ProductionItem(command.Type, 0));
        return CommandResult.Accepted;
    }

    private static CommandResult Cancel(GameState state, CancelProduction command) =>
        Remove(EconomyOf(state, command).Queue, command.Index);

    private static CommandResult Cancel(GameState state, CancelConstruction command) =>
        Remove(EconomyOf(state, command).Construction, command.Index);

    private static CommandResult Remove<T>(List<T> queue, int index)
    {
        if (index < 0 || index >= queue.Count)
        {
            return CommandResult.NotInQueue;
        }

        queue.RemoveAt(index);
        return CommandResult.Accepted;
    }

    private static CommandResult SetMode(GameState state, SetEconomyMode command)
    {
        var economy = EconomyOf(state, command);
        if (!Enum.IsDefined(command.Mode) || command.Mode == economy.Mode)
        {
            return CommandResult.InvalidValue;
        }

        if (command.Mode == EconomyMode.War)
        {
            // Nobody has to wait while enemies attack.
            if (!state.EnemiesOf(command.Issuer).Any())
            {
                return CommandResult.NotAtWar;
            }
        }
        else if (economy.ModeSince is { } since && state.Now.HoursSinceStart - since.HoursSinceStart < EconomySystem.ModeDays * 24)
        {
            return CommandResult.ChangedRecently;
        }

        (economy.Mode, economy.ModeSince) = (command.Mode, state.Now);
        return CommandResult.Accepted;
    }

    private static CommandResult Build(GameState state, BuildFactory command)
    {
        if (!state.World.TryGetIndex(command.Province, out var province))
        {
            return CommandResult.UnknownProvince;
        }

        var check = CheckSite(state, command.Issuer, province);
        if (check == CommandResult.Accepted)
        {
            EconomyOf(state, command).Construction.Add(new ConstructionItem(command.Province, 0));
        }

        return check;
    }

    /// <summary>Whether a country can order another factory in a province. Those in the queue need room as well.</summary>
    public static CommandResult CheckSite(GameState state, CountryId country, int province)
    {
        if (state.World.GetOwner(province) != country || state.World.GetController(province) != country)
        {
            return CommandResult.NotYourProvince;
        }

        var queue = state.Economies[state.World.IndexOf(country)].Construction;
        if (queue.Count >= EconomySystem.QueueLimit)
        {
            return CommandResult.QueueFull;
        }

        var id = state.World.Provinces[province].Id;
        return state.World.GetIndustry(province) + queue.Count(item => item.Province == id && !item.IsFortification) < state.World.GetMaxIndustry(province)
            ? CommandResult.Accepted
            : CommandResult.NoRoom;
    }

    private static CommandResult Build(GameState state, BuildFortification command)
    {
        if (!state.World.TryGetIndex(command.Province, out var province))
        {
            return CommandResult.UnknownProvince;
        }

        var check = CheckFortification(state, command.Issuer, province);
        if (check == CommandResult.Accepted)
        {
            EconomyOf(state, command).Construction.Add(new ConstructionItem(command.Province, 0, IsFortification: true));
        }

        return check;
    }

    /// <summary>Whether a country can order another level of fortifications in a province. Those in the queue count as well.</summary>
    public static CommandResult CheckFortification(GameState state, CountryId country, int province)
    {
        if (state.World.GetOwner(province) != country || state.World.GetController(province) != country)
        {
            return CommandResult.NotYourProvince;
        }

        var queue = state.Economies[state.World.IndexOf(country)].Construction;
        if (queue.Count >= EconomySystem.QueueLimit)
        {
            return CommandResult.QueueFull;
        }

        var id = state.World.Provinces[province].Id;
        return state.World.GetFortification(province) + queue.Count(item => item.Province == id && item.IsFortification) < state.Land.MostLevels
            ? CommandResult.Accepted
            : CommandResult.NoRoom;
    }

    private static CommandResult SetShare(GameState state, SetConstructionShare command)
    {
        if (command.Percent is < 0 or > 100)
        {
            return CommandResult.InvalidValue;
        }

        EconomyOf(state, command).ConstructionPercent = command.Percent;
        return CommandResult.Accepted;
    }

    private static CommandResult SetShare(GameState state, SetModernisationShare command)
    {
        if (command.Percent is < 0 or > 100)
        {
            return CommandResult.InvalidValue;
        }

        EconomyOf(state, command).ModernisationPercent = command.Percent;
        return CommandResult.Accepted;
    }

    private static CommandResult SetSpending(GameState state, SetSpending command)
    {
        if (command.Social is < 0 or > 100 || command.Science is < 0 or > 100)
        {
            return CommandResult.InvalidValue;
        }

        var economy = EconomyOf(state, command);
        economy.Spending = economy.Spending with { Social = command.Social, Science = command.Science };
        return CommandResult.Accepted;
    }

    private static CommandResult Queue(GameState state, QueueResearch command)
    {
        var tree = state.Catalog.Technologies;
        if (!tree.TryGetIndex(command.Technology, out var wanted))
        {
            return CommandResult.UnknownTechnology;
        }

        var research = ResearchOf(state, command);
        if (!research.IsAvailable[wanted])
        {
            return CommandResult.ForeignTechnology;
        }

        if (research.Knows(wanted) || research.Queue.Contains(wanted))
        {
            return CommandResult.AlreadyResearched;
        }

        Add(wanted);
        return CommandResult.Accepted;

        void Add(int technology)
        {
            if (!research.Knows(technology) && !research.Queue.Contains(technology))
            {
                Array.ForEach(tree.Requires[technology], Add);
                research.Queue.Add(technology);
            }
        }
    }

    private static CommandResult Cancel(GameState state, CancelResearch command)
    {
        var tree = state.Catalog.Technologies;
        var research = ResearchOf(state, command);
        if (!tree.TryGetIndex(command.Technology, out var removed) || !research.Queue.Remove(removed))
        {
            return CommandResult.NotInQueue;
        }

        // Later entries can require it, and others can require those.
        var gone = new HashSet<int> { removed };
        research.Queue.RemoveAll(technology => Array.Exists(tree.Requires[technology], gone.Contains) && gone.Add(technology));
        return CommandResult.Accepted;
    }

    private static CommandResult SetAutomatic(GameState state, SetAutomaticResearch command)
    {
        ResearchOf(state, command).IsAutomatic = command.IsAutomatic;
        return CommandResult.Accepted;
    }

    private static CountryResearch ResearchOf(GameState state, GameCommand command) =>
        state.Research[state.World.IndexOf(command.Issuer)];

    private static CommandResult Trade(GameState state, SetTrade command)
    {
        if (!state.Catalog.TryGetIndex(command.Good, out var good) || state.Catalog.Goods[good].Price == 0)
        {
            return CommandResult.UnknownGood;
        }

        var economy = EconomyOf(state, command);
        (economy.MayImport[good], economy.MayExport[good]) = (command.MayImport, command.MayExport);
        return CommandResult.Accepted;
    }

    private static CountryEconomy EconomyOf(GameState state, GameCommand command) =>
        state.Economies[state.World.IndexOf(command.Issuer)];

    private static CommandResult Create(GameState state, CreateArmyGroup command)
    {
        if (command.Divisions.Count == 0 || !OwnsAll(state, command.Issuer, command.Divisions))
        {
            return CommandResult.NotYourDivision;
        }

        if (!AreOnLand(state, command.Divisions))
        {
            return CommandResult.AtSea;
        }

        var used = state.ArmyGroups.Values.Where(group => group.Owner == command.Issuer).Select(group => group.Number).ToHashSet();
        var number = 1;
        while (used.Contains(number))
        {
            number++;
        }

        var created = new ArmyGroup(state.NextArmyGroup, command.Issuer, number);
        state.NextArmyGroup = new ArmyGroupId(created.Id.Value + 1);
        state.ArmyGroups.Add(created.Id, created);
        Join(state, command.Divisions, created.Id);
        return CommandResult.Accepted;
    }

    private static CommandResult Assign(GameState state, AssignToArmyGroup command)
    {
        if (command.Group is { } id && !Owns(state, command.Issuer, id))
        {
            return CommandResult.NotYourArmyGroup;
        }

        if (!OwnsAll(state, command.Issuer, command.Divisions))
        {
            return CommandResult.NotYourDivision;
        }

        if (command.Group is not null && !AreOnLand(state, command.Divisions))
        {
            return CommandResult.AtSea;
        }

        Join(state, command.Divisions, command.Group);
        return CommandResult.Accepted;
    }

    private static CommandResult SetOrder(GameState state, SetArmyGroupOrder command)
    {
        if (!Owns(state, command.Issuer, command.Group))
        {
            return CommandResult.NotYourArmyGroup;
        }

        var valid = command.Target is { } target
            ? target != command.Issuer && state.World.Exists(target)
            : command.Order == ArmyGroupOrder.None;
        if (!valid)
        {
            return CommandResult.InvalidCountry;
        }

        var group = state.ArmyGroups[command.Group];
        (group.Order, group.Target) = (command.Order, command.Target);
        return CommandResult.Accepted;
    }

    private static CommandResult CheckOwn(GameState state, CountryId issuer, DivisionId id, out Division division)
    {
        division = state.FindDivision(id)!;
        return division is null || division.Owner != issuer
            ? CommandResult.NotYourDivision
            : division.IsRetreating ? CommandResult.Retreating : CommandResult.Accepted;
    }

    private static bool Owns(GameState state, CountryId issuer, ArmyGroupId id) =>
        state.ArmyGroups.TryGetValue(id, out var group) && group.Owner == issuer;

    private static bool OwnsAll(GameState state, CountryId issuer, IReadOnlyList<DivisionId> divisions) =>
        divisions.All(id => state.FindDivision(id)?.Owner == issuer);

    private static bool AreOnLand(GameState state, IReadOnlyList<DivisionId> divisions) =>
        divisions.All(id => state.FindDivision(id)!.Type.IsLand);

    private static void Join(GameState state, IReadOnlyList<DivisionId> divisions, ArmyGroupId? group)
    {
        foreach (var id in divisions)
        {
            state.FindDivision(id)!.ArmyGroup = group;
        }

        RemoveEmptyGroups(state);
    }

    /// <summary>Otherwise the army group would soon replace the order with its own.</summary>
    private static void Leave(GameState state, Division division)
    {
        if (division.ArmyGroup is not null)
        {
            division.ArmyGroup = null;
            RemoveEmptyGroups(state);
        }
    }

    /// <summary>Army groups without divisions do not exist.</summary>
    public static void RemoveEmptyGroups(GameState state)
    {
        foreach (var group in state.ArmyGroups.Keys.Except(state.Divisions.Select(division => division.ArmyGroup).OfType<ArmyGroupId>()).ToArray())
        {
            state.ArmyGroups.Remove(group);
        }
    }
}
