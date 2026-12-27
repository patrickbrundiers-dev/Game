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

        foreach (var saved in snapshot.Factories)
        {
            Check(saved.Count >= 0 && state.World.TryGetIndex(saved.Province, out var province), $"Industry of {saved.Province}");
            state.SetIndustry(state.World.IndexOf(saved.Province), saved.Count);
        }

        var economies = snapshot.Economies.ToLookup(saved => saved.Country);
        Check(economies.All(group => state.World.Exists(group.Key) && group.Count() == 1), "The list of economies");
        for (var country = 0; country < state.World.Countries.Count; country++)
        {
            if (economies[state.World.Countries[country].Id].SingleOrDefault() is { } saved)
            {
                Restore(state, state.Economies[country], saved);
            }
            else
            {
                EconomySystem.Begin(state, country);
            }
        }

        foreach (var division in snapshot.Divisions)
        {
            Restore(state, division);
        }
    }

    private static void Restore(GameState state, CountryEconomy economy, EconomySnapshot saved)
    {
        Check(
            Enum.IsDefined(saved.Mode)
            && saved.FormedDivisions >= 0 && saved.Money >= 0 && saved.Fallen >= 0
            && saved.ConstructionPercent is >= 0 and <= 100
            && saved.Queue.All(item => state.Catalog.UnitTypes.ContainsKey(item.Type)
                && item.Progress >= 0 && item.Progress <= state.Catalog.DivisionOf(item.Type).Size)
            && saved.Construction.All(item => state.World.TryGetIndex(item.Province, out _)
                && item.Progress >= 0 && item.Progress <= state.Catalog.Factory.Size),
            $"Economy of {saved.Country}");
        economy.FormedDivisions = saved.FormedDivisions;
        economy.Mode = saved.Mode;
        economy.ModeSince = saved.ModeSince;
        economy.ConstructionPercent = saved.ConstructionPercent;
        economy.Money = saved.Money;
        economy.Fallen = saved.Fallen;
        economy.LacksFuel = saved.LacksFuel;
        economy.Queue.AddRange(saved.Queue);
        economy.Construction.AddRange(saved.Construction);
        foreach (var entry in saved.Goods)
        {
            Check(
                state.Catalog.TryGetIndex(entry.Good, out var good) && entry.Stock >= 0 && entry.Usage >= 0,
                $"{entry.Good} of {saved.Country}");
            economy.Stock[good] = entry.Stock;
            economy.Usage[good] = entry.Usage;
            economy.MayImport[good] = entry.MayImport;
            economy.MayExport[good] = entry.MayExport;
        }
    }

    private static void Restore(GameState state, DivisionSnapshot saved)
    {
        if (!state.Catalog.UnitTypes.TryGetValue(saved.Type, out var type))
        {
            throw new ArgumentException($"Division {saved.Id} has unknown type {saved.Type}.", nameof(saved));
        }

        state.World.GetCountry(saved.Owner);
        var division = new Division(
            saved.Id, saved.Name, saved.ShortName, type, saved.Owner, state.IndexOf(saved.Location))
        {
            Path = new Queue<int>(saved.Path.Select(state.IndexOf)),
            StageHoursLeft = saved.StageHoursLeft,
            Strength = saved.Strength,
            Organisation = saved.Organisation,
            IsRetreating = saved.IsRetreating,
            ArmyGroup = saved.ArmyGroup,
        };

        var valid = saved.Id.Value > 0 && saved.Id < state.NextDivision
            && saved.Strength is > 0 and <= DivisionCondition.Full
            && saved.Organisation is >= 0 and <= DivisionCondition.Full
            && (!saved.IsRetreating || saved.Path.Count > 0)
            && (!type.IsNaval || (state.Graph.IsSea(division.Location) && division.Path.All(state.Graph.IsSea)))
            && (type.IsNaval || !state.Graph.IsSea(division.Location) || division.Path.Count > 0)
            && (saved.ArmyGroup is not { } id || (state.ArmyGroups.TryGetValue(id, out var group) && group.Owner == saved.Owner));
        var from = division.Location;
        foreach (var to in division.Path)
        {
            valid &= state.Graph.AreLinked(from, to);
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
