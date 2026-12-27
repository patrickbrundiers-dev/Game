using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Fills the state from a saved game and refuses games that contradict themselves.</summary>
internal static class SnapshotReader
{
    /// <exception cref="ArgumentException">The saved game contradicts itself or the scenario.</exception>
    public static void Restore(GameState state, GameSnapshot snapshot)
    {
        state.NextDivision = snapshot.NextDivision;
        state.NextArmyGroup = snapshot.NextArmyGroup;
        foreach (var war in snapshot.Wars)
        {
            Check(state.World.Exists(war.First) && state.World.Exists(war.Second) && war.First < war.Second && war.Since <= snapshot.Time, $"War {war}");
            state.Relations.AddWar(war.First, war.Second, war.Since);
        }

        foreach (var treaty in snapshot.Treaties)
        {
            Check(
                Enum.IsDefined(treaty.Kind)
                && state.World.Exists(treaty.First) && state.World.Exists(treaty.Second) && treaty.First != treaty.Second
                && (treaty.Kind == TreatyKind.Guarantee || treaty.First < treaty.Second)
                && !state.IsAtWar(treaty.First, treaty.Second)
                && state.Relations.TryAdd(treaty),
                $"{treaty}");
        }

        foreach (var offer in snapshot.Offers)
        {
            Check(
                Enum.IsDefined(offer.Kind)
                && state.World.Exists(offer.From) && state.World.Exists(offer.To) && offer.From != offer.To
                && state.Relations.TryAdd(offer),
                $"{offer}");
        }

        foreach (var saved in snapshot.ArmyGroups)
        {
            var group = new ArmyGroup(saved.Id, saved.Owner, saved.Number) { Order = saved.Order, Target = saved.Target };
            Check(
                saved.Id.Value > 0 && saved.Id < snapshot.NextArmyGroup
                && state.World.Exists(saved.Owner)
                && Enum.IsDefined(saved.Order)
                && (saved.Target is { } target ? state.World.Exists(target) : saved.Order == ArmyGroupOrder.None)
                && state.ArmyGroups.TryAdd(saved.Id, group),
                $"Army group {saved.Id}");
        }

        foreach (var saved in snapshot.Production)
        {
            var production = new Production { FormedDivisions = saved.FormedDivisions };
            production.Queue.AddRange(saved.Queue);
            Check(
                state.World.Exists(saved.Country)
                && saved.Queue.All(item => state.UnitTypes.ContainsKey(item.Type) && item.Progress >= 0)
                && state.Production.TryAdd(saved.Country, production),
                $"Production of {saved.Country}");
        }

        foreach (var division in snapshot.Divisions)
        {
            Restore(state, division);
        }
    }

    private static void Restore(GameState state, DivisionSnapshot saved)
    {
        if (!state.UnitTypes.TryGetValue(saved.Type, out var type))
        {
            throw new ArgumentException($"Division {saved.Id} has unknown type {saved.Type}.", nameof(saved));
        }

        state.World.GetCountry(saved.Owner);
        var division = new Division(
            saved.Id, saved.Name, saved.ShortName, type, saved.Owner, state.World.IndexOf(saved.Location))
        {
            Path = new Queue<int>(saved.Path.Select(state.World.IndexOf)),
            StageHoursLeft = saved.StageHoursLeft,
            Strength = saved.Strength,
            Organisation = saved.Organisation,
            IsRetreating = saved.IsRetreating,
            ArmyGroup = saved.ArmyGroup,
        };

        var valid = saved.Id.Value > 0 && saved.Id < state.NextDivision
            && saved.Strength is > 0 and <= DivisionCondition.Full
            && saved.Organisation is >= 0 and <= DivisionCondition.Full
            && (!saved.IsRetreating || saved.Path.Count == 1)
            && (saved.ArmyGroup is not { } id || (state.ArmyGroups.TryGetValue(id, out var group) && group.Owner == saved.Owner));
        var from = division.Location;
        foreach (var to in division.Path)
        {
            valid &= state.Graph.GetNeighbours(from).Any(link => link.Province == to);
            from = to;
        }

        valid = valid && (division.Path.Count == 0
            ? saved.StageHoursLeft == 0
            : saved.StageHoursLeft > 0 && saved.StageHoursLeft <= state.StageHours(division));
        Check(valid && state.TryAdd(division), $"Division {saved.Id}");
    }

    private static void Check(bool valid, string what)
    {
        if (!valid)
        {
            throw new ArgumentException($"{what} contradicts itself.");
        }
    }
}
