using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Checks and carries out commands. A rejected command changes nothing.</summary>
internal static class CommandHandler
{
    public static CommandResult Execute(GameState state, GameCommand command) => command switch
    {
        MoveDivision move => Move(state, move),
        StopDivision stop => Stop(state, stop),
        DeclareWar declare => Declare(state, declare),
        ProduceDivision produce => Produce(state, produce),
        CancelProduction cancel => Cancel(state, cancel),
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

        if (!state.World.TryGetIndex(command.Target, out var target))
        {
            return CommandResult.UnknownProvince;
        }

        if (!state.MayEnter(command.Issuer, target))
        {
            return CommandResult.NoAccess;
        }

        if (!state.TryOrder(division, target))
        {
            return CommandResult.NoPath;
        }

        Leave(state, division);
        return CommandResult.Accepted;
    }

    private static CommandResult Stop(GameState state, StopDivision command)
    {
        var check = CheckOwn(state, command.Issuer, command.Division, out var division);
        if (check == CommandResult.Accepted)
        {
            GameState.Stop(division);
            Leave(state, division);
        }

        return check;
    }

    private static CommandResult Declare(GameState state, DeclareWar command)
    {
        if (command.Issuer == command.Target
            || !state.World.Exists(command.Target)
            || !state.World.GetProvincesOf(command.Target).Any()
            || !state.World.GetProvincesOf(command.Issuer).Any())
        {
            return CommandResult.InvalidCountry;
        }

        if (state.IsAtWar(command.Issuer, command.Target))
        {
            return CommandResult.AlreadyAtWar;
        }

        state.AddWar(command.Issuer, command.Target);
        state.Report(new WarDeclared(
            state.Now, command.Issuer, command.Target, state.PowerOf(command.Issuer), state.PowerOf(command.Target)));
        return CommandResult.Accepted;
    }

    private static CommandResult Produce(GameState state, ProduceDivision command)
    {
        if (!state.UnitTypes.ContainsKey(command.Type))
        {
            return CommandResult.UnknownUnitType;
        }

        if (!state.Production.TryGetValue(command.Issuer, out var production))
        {
            production = new Production();
            state.Production.Add(command.Issuer, production);
        }

        if (production.Queue.Count >= EconomySystem.QueueLimit)
        {
            return CommandResult.QueueFull;
        }

        production.Queue.Add(new ProductionItem(command.Type, 0));
        return CommandResult.Accepted;
    }

    private static CommandResult Cancel(GameState state, CancelProduction command)
    {
        if (!state.Production.TryGetValue(command.Issuer, out var production)
            || command.Index < 0
            || command.Index >= production.Queue.Count)
        {
            return CommandResult.NotInQueue;
        }

        production.Queue.RemoveAt(command.Index);
        return CommandResult.Accepted;
    }

    private static CommandResult Create(GameState state, CreateArmyGroup command)
    {
        if (command.Divisions.Count == 0 || !OwnsAll(state, command.Issuer, command.Divisions))
        {
            return CommandResult.NotYourDivision;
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

    private static void RemoveEmptyGroups(GameState state)
    {
        foreach (var group in state.ArmyGroups.Keys.Except(state.Divisions.Select(division => division.ArmyGroup).OfType<ArmyGroupId>()).ToArray())
        {
            state.ArmyGroups.Remove(group);
        }
    }
}
