using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Fills the state from a saved game and refuses games that contradict themselves.</summary>
internal static class SnapshotReader
{
    /// <summary>More inhabitants, in thousandths, than any province can have.</summary>
    private const long MostPeople = 100_000_000_000_000;

    /// <exception cref="ArgumentException">The saved game contradicts itself or the scenario.</exception>
    public static void Restore(GameState state, GameSnapshot snapshot, GameTime start, bool hasNewBorders)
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

        foreach (var duty in snapshot.Duties)
        {
            Check(
                state.World.Exists(duty.Country) && state.World.Exists(duty.To) && duty.Country != duty.To
                && duty.Percent is >= 0 and <= PeaceTerms.MostPercent
                && !state.IsAtWar(duty.Country, duty.To)
                && !state.Relations.Duties.Any(other => (other.Country, other.To) == (duty.Country, duty.To)),
                $"{duty}");
            state.Relations.Add(duty);
        }

        foreach (var dependency in snapshot.Dependencies ?? [])
        {
            Check(
                state.World.Exists(dependency.Subject) && state.World.Exists(dependency.Overlord)
                && dependency.Autonomy is >= 0 and < Dependency.Full && dependency.Since <= snapshot.Time
                && state.IsAllied(dependency.Subject, dependency.Overlord)
                && state.Relations.FindDependency(dependency.Subject) is null
                && !snapshot.Dependencies!.Any(other => other.Subject == dependency.Overlord),
                $"{dependency}");
            state.Relations.Set(dependency);
        }

        foreach (var support in snapshot.Supports ?? [])
        {
            Check(
                state.World.Exists(support.Supporter) && state.World.Exists(support.Recipient) && support.Supporter != support.Recipient
                && support.Since <= snapshot.Time && support.Money >= 0 && support.Arms >= 0
                && support.MoneyPercent is >= 0 and <= ForeignSupport.MostPercent && support.ArmsPercent is >= 0 and <= ForeignSupport.MostPercent
                && support.Tension is >= 0 and <= ForeignSupport.Full
                && state.Relations.FindSupport(support.Supporter, support.Recipient) is null,
                $"{support}");
            state.Relations.Set(support);
        }

        foreach (var wish in snapshot.Wishes ?? [])
        {
            Check(
                Enum.IsDefined(wish.Kind) && Enum.IsDefined(wish.State) && state.World.Exists(wish.From) && state.World.Exists(wish.To) && wish.From != wish.To
                && wish.Percent is >= 0 and <= ForeignSupport.MostPercent && (wish.Percent > 0) == (wish.Kind == WishKind.Arms)
                && (wish.Province is { } province ? state.World.TryGetIndex(province, out _) : wish.Kind is not (WishKind.Landing or WishKind.Fortification or WishKind.Factory))
                && (wish.Start is not null) == (wish is { Kind: WishKind.Landing, State: WishState.Granted })
                && state.Wishes.Find(wish.From, wish.To, wish.Kind) is null,
                $"{wish}");
            state.Wishes.Set(wish);
        }

        RestoreNuclear(state, snapshot.Nuclear);
        foreach (var founded in snapshot.Founded ?? [])
        {
            Check(
                state.World.Exists(founded.Country) && state.World.IsColony(state.World.IndexOf(founded.Country)) && founded.Since <= snapshot.Time,
                $"{founded}");
            state.World.Found(state.World.IndexOf(founded.Country), founded.Since);
        }

        foreach (var conference in snapshot.Conferences)
        {
            Check(
                state.World.Exists(conference.Loser) && state.World.Exists(conference.Victor) && conference.Loser != conference.Victor
                && conference.Partners.All(state.World.Exists)
                && conference.Provinces.All(province => state.World.TryGetIndex(province, out _))
                && state.Conferences.TryAdd((conference.Loser, conference.Victor), conference),
                $"The conference of {conference.Victor} about {conference.Loser}");
        }

        foreach (var memory in snapshot.Memories)
        {
            Check(
                Enum.IsDefined(memory.Kind) && state.World.Exists(memory.Holder) && state.World.Exists(memory.About)
                && memory.Holder != memory.About && memory.Since <= snapshot.Time,
                $"{memory}");
            state.Memories.Add(memory);
        }

        RestoreEvents(state, snapshot);
        foreach (var (country, points) in snapshot.Unrest)
        {
            Check(state.World.Exists(country) && points is >= 0 and <= Unrest.Full, $"Unrest in {country}");
            state.Unrest[state.World.IndexOf(country)] = points;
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

        foreach (var (id, permille) in snapshot.Damage)
        {
            Check(permille is > 0 and < Catalog.Unit && state.World.TryGetIndex(id, out _), $"Damage in {id}");
            state.World.SetDamage(state.World.IndexOf(id), permille);
        }

        Check(
            snapshot.Populations.Count == 0
                || snapshot.Populations.Select(entry => entry.Province).Order().SequenceEqual(state.World.Provinces.Select(province => province.Id)),
            "The list of populations");
        foreach (var (id, count) in snapshot.Populations)
        {
            Check(count is >= 0 and <= MostPeople, $"Population of {id}");
            state.World.SetPopulation(state.World.IndexOf(id), count);
        }

        foreach (var (id, level) in snapshot.Fortifications)
        {
            Check(level >= 0 && level <= state.Land.MostLevels && state.World.TryGetIndex(id, out _), $"Fortifications of {id}");
            state.World.SetFortification(state.World.IndexOf(id), level);
        }

        RestoreResearch(state, snapshot, start);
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

        if (snapshot.Economies.Count == 0)
        {
            FinanceSystem.Begin(state, snapshot.Time);
        }

        RestorePolitics(state, snapshot, start);

        // Crises and satisfaction change what the industry yields.
        state.Industry.Forget();

        foreach (var division in snapshot.Divisions)
        {
            Restore(state, division, mayBeTooSlow: snapshot.Research.Count == 0 || hasNewBorders);
        }
    }

    private static void RestoreEvents(GameState state, GameSnapshot snapshot)
    {
        var book = state.Events;
        if (snapshot.Events is not { } saved)
        {
            // Whatever should have happened before the game knew events does not come all at once now.
            book.Random = snapshot.Time.HoursSinceStart;
            foreach (var definition in book.Dated.Where(definition => definition.From < snapshot.Time))
            {
                book.Past.Add((definition.Id, definition.Country!.Value), snapshot.Time);
            }

            return;
        }

        book.Random = saved.Random;

        // A later version of the scenario may lack an event. Whatever belongs to it is dropped, the news about it as well.
        foreach (var open in saved.Open.Where(open => book.Exists(open.Event)))
        {
            Check(
                state.World.Exists(open.Country) && (open.Partner is not { } partner || state.World.Exists(partner))
                && (open.Province is not { } province || state.World.TryGetIndex(province, out _))
                && book.Get(open.Event).Choices.Count > 0
                && book.Open.TryAdd((open.Country, open.Event), open),
                $"{open}");
        }

        foreach (var planned in saved.Planned.Where(planned => book.Exists(planned.Event)))
        {
            Check(state.World.Exists(planned.Country) && state.World.Exists(planned.Partner), $"{planned}");
            book.Planned.Add(planned);
        }

        foreach (var past in saved.Past.Where(past => book.Exists(past.Event)))
        {
            Check(state.World.Exists(past.Country) && past.Time <= snapshot.Time && book.Past.TryAdd((past.Event, past.Country), past.Time), $"{past}");
        }

        foreach (var improvement in saved.Improvements)
        {
            Check(state.World.Exists(improvement.Country) && Enum.IsDefined(improvement.Kind), $"{improvement}");
            EventRulebook.Improve(state, improvement);
        }

        foreach (var item in saved.News.Where(item => item.Kind != NewsKind.Event || book.Exists(new WorldEventId(item.Subject!))))
        {
            Check(
                Enum.IsDefined(item.Kind) && item.Time <= snapshot.Time
                && state.World.Exists(item.First) && (item.Second is not { } second || state.World.Exists(second)),
                $"{item}");
            book.News.Add(item);
        }
    }

    private static void RestorePolitics(GameState state, GameSnapshot snapshot, GameTime start)
    {
        if (snapshot.Politics is not { } all)
        {
            PoliticsSystem.Begin(state, snapshot.Time, start);
            return;
        }

        if (state.Catalog.Politics is not { } rules)
        {
            Check(all.Count == 0, "The list of domestic politics");
            return;
        }

        // Older games lack the countries that can come into being. Those begin as the scenario describes them.
        Check(
            all.Select(saved => saved.Country).Distinct().Count() == all.Count && all.All(saved => state.World.Exists(saved.Country))
            && state.World.Countries.All(country => all.Any(saved => saved.Country == country.Id) || !state.IsAlive(country.Id)),
            "The list of domestic politics");
        foreach (var saved in all)
        {
            var politics = state.Politics[state.World.IndexOf(saved.Country)]!;
            Check(
                Enum.IsDefined(saved.Form) && Enum.IsDefined(saved.Policy)
                && rules.Parties.Any(party => party.Id == saved.Ruling)
                && saved.Satisfaction is >= 0 and <= Politics.Full && saved.Weariness is >= 0 and <= Politics.MostWeariness && saved.NewFallen >= 0
                && saved.Support.Select(entry => entry.Party).SequenceEqual(rules.Parties.Select(party => party.Id))
                && saved.Support.All(entry => entry.Permille >= 0) && saved.Support.Sum(entry => entry.Permille) == Politics.Full,
                $"Domestic politics of {saved.Country}");
            (politics.Form, politics.Ruling) = (saved.Form, PoliticsRulebook.IndexOf(rules, saved.Ruling));
            politics.RulingSince = saved.RulingSince;
            (politics.Satisfaction, politics.Weariness, politics.NewFallen) = (saved.Satisfaction, saved.Weariness, saved.NewFallen);
            (politics.Policy, politics.NextElection, politics.FormSince) = (saved.Policy, saved.NextElection, saved.FormSince);
            politics.SetSupport([.. saved.Support.Select(entry => (long)entry.Permille)]);
        }
    }

    private static void RestoreNuclear(GameState state, NuclearSnapshot? saved)
    {
        if (saved is null)
        {
            return;
        }

        Check(saved.Soot is >= 0 and <= NuclearSnapshot.FullSoot, "The soot in the sky");
        Check(saved.Forces.Select(force => force.Country).Distinct().Count() == saved.Forces.Count, "The list of nuclear weapons");
        foreach (var force in saved.Forces)
        {
            Check(
                state.World.Exists(force.Country) && force.Percent is >= 0 and <= NuclearForce.MostPercent
                && force.Work is >= 0 and < NuclearRules.PlantWork && force.Warheads is >= 0 and <= NuclearForce.MostWarheads
                && force.Shock is >= 0 and <= NuclearForce.MostShock,
                $"{force}");
            state.Nuclear.Forces[state.World.IndexOf(force.Country)] = force;
        }

        foreach (var (province, permille) in saved.Fallout)
        {
            Check(state.World.TryGetIndex(province, out var index) && permille is > 0 and <= ProvinceFallout.Full, $"Fallout in {province}");
            state.Nuclear.Fallout[index] = permille;
        }

        state.Nuclear.Soot = saved.Soot;
    }

    private static void RestoreResearch(GameState state, GameSnapshot snapshot, GameTime start)
    {
        var tree = state.Catalog.Technologies;
        var researches = snapshot.Research.ToLookup(saved => saved.Country);
        Check(researches.All(group => state.World.Exists(group.Key) && group.Count() == 1), "The list of researches");
        for (var country = 0; country < state.World.Countries.Count; country++)
        {
            if (researches[state.World.Countries[country].Id].SingleOrDefault() is not { } saved)
            {
                ResearchSystem.Begin(state, country, start, snapshot.Time);
                continue;
            }

            var research = state.Research[country];
            research.IsAutomatic = saved.IsAutomatic;
            foreach (var technology in saved.Known.Select(IndexOf).Order())
            {
                Check(research.IsOpen(technology) && !research.Knows(technology), $"Research of {saved.Country}");
                research.Learn(technology);
            }

            foreach (var (id, points) in saved.Progress)
            {
                var technology = IndexOf(id);
                Check(!research.Knows(technology) && points >= 0 && points <= tree.All[technology].Cost * 1000L, $"{id} of {saved.Country}");
                research.Progress[technology] = points;
            }

            foreach (var technology in saved.Queue.Select(IndexOf))
            {
                Check(
                    research.IsAvailable[technology] && !research.Knows(technology) && !research.Queue.Contains(technology)
                    && Array.TrueForAll(tree.Requires[technology], required => research.Knows(required) || research.Queue.Contains(required)),
                    $"The research queue of {saved.Country}");
                research.Queue.Add(technology);
            }

            if (snapshot.LacksAirForces)
            {
                ResearchSystem.Begin(state, country, start, snapshot.Time, ResearchBranch.Air);
            }
        }

        int IndexOf(TechnologyId id)
        {
            Check(tree.TryGetIndex(id, out var technology), $"Technology {id}");
            return technology;
        }
    }

    private static void Restore(GameState state, CountryEconomy economy, EconomySnapshot saved)
    {
        Check(
            Enum.IsDefined(saved.Mode)
            && saved.FormedDivisions >= 0 && saved.Money >= 0 && saved.Fallen >= 0 && saved.Mourned >= 0
            && saved.Spending is { Social: >= 0 and <= 100, Science: >= 0 and <= 100 }
            && saved.Spending is { SocialLevel: >= 0 and <= CountryEconomy.FullLevel, ScienceLevel: >= 0 and <= CountryEconomy.FullLevel }
            && saved.Finances is { Debt: >= 0, Crisis: >= 0 and <= Finances.WorstCrisis, CrisisPeak: >= 0 and <= Finances.WorstCrisis }
            && Enum.IsDefined(saved.Finances.Policy)
            && (saved.Finances == default || state.Catalog.Finance is not null)
            && saved.ConstructionPercent is >= 0 and <= 100
            && saved.ModernisationPercent is >= 0 and <= 100 && saved.ModernisationWork >= 0
            && saved.Queue.All(item => state.Catalog.UnitTypes.ContainsKey(item.Type)
                && item.Progress >= 0 && item.Progress <= state.Catalog.DivisionOf(item.Type).Size)
            && saved.Construction.All(item => state.World.TryGetIndex(item.Province, out _)
                && item.Progress >= 0
                && item.Progress <= (item.IsFortification ? state.Catalog.Fortification?.Size ?? 0 : state.Catalog.Factory.Size)),
            $"Economy of {saved.Country}");
        economy.FormedDivisions = saved.FormedDivisions;
        economy.Mode = saved.Mode;
        economy.ModeSince = saved.ModeSince;
        economy.ConstructionPercent = saved.ConstructionPercent;
        economy.Money = saved.Money;
        economy.Fallen = saved.Fallen;
        economy.Mourned = saved.Mourned;
        economy.Spending = saved.Spending;
        economy.Finances = saved.Finances;
        economy.LacksFuel = saved.LacksFuel;
        economy.ModernisationPercent = saved.ModernisationPercent;
        economy.ModernisationWork = saved.ModernisationWork;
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

    private static void Restore(GameState state, DivisionSnapshot saved, bool mayBeTooSlow)
    {
        if (!state.Catalog.UnitTypes.TryGetValue(saved.Type, out var type))
        {
            throw new ArgumentException($"Division {saved.Id} has unknown type {saved.Type}.", nameof(saved));
        }

        state.World.GetCountry(saved.Owner);
        Check(
            saved.Origin is not { } origin || (state.World.Exists(origin) && state.Relations.FindSupport(origin, saved.Owner) is not null),
            $"Division {saved.Id}");
        var division = new Division(
            saved.Id, saved.Name, saved.ShortName, type, saved.Owner, state.IndexOf(saved.Location),
            state.Research[state.World.IndexOf(saved.Origin ?? saved.Owner)], saved.Origin)
        {
            Path = new Queue<int>(saved.Path.Select(state.IndexOf)),
            StageHoursLeft = saved.StageHoursLeft,
            Strength = saved.Strength,
            Organisation = saved.Organisation,
            IsRetreating = saved.IsRetreating,
            ArmyGroup = saved.ArmyGroup,
            Mission = saved.Mission,
        };

        if (mayBeTooSlow)
        {
            // Knowledge that an old game gets afterwards makes it faster, and new borders can make its way shorter.
            division.StageHoursLeft = Math.Min(division.StageHoursLeft, state.StageHours(division));
        }

        var valid = saved.Id.Value > 0 && saved.Id < state.NextDivision
            && saved.Strength is > 0 and <= DivisionCondition.Full
            && saved.Organisation is >= 0 and <= DivisionCondition.Full
            && (!saved.IsRetreating || saved.Path.Count > 0)
            && Enum.IsDefined(saved.Mission) && (type.IsAir || saved.Mission == AirMission.Rest)
            && (!type.IsNaval || (state.Graph.IsSea(division.Location) && division.Path.All(state.Graph.IsSea)))
            && (type.IsNaval || !state.Graph.IsSea(division.Location) || (type.IsLand && division.Path.Count > 0))
            && (saved.ArmyGroup is not { } id || (state.ArmyGroups.TryGetValue(id, out var group) && group.Owner == saved.Owner));
        var from = division.Location;
        foreach (var to in division.Path)
        {
            valid &= type.IsAir ? division.Path.Count == 1 && !state.Graph.IsSea(to) : state.Graph.AreLinked(from, to);
            from = to;
        }

        valid = valid && (division.Path.Count == 0
            ? saved.StageHoursLeft == 0
            : division.StageHoursLeft > 0 && division.StageHoursLeft <= state.MostStageHours(division));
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
