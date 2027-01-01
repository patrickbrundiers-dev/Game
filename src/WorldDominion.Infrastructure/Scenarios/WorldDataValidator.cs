using WorldDominion.Contracts;

namespace WorldDominion.Infrastructure.Scenarios;

/// <summary>Checks that a scenario is complete and free of contradictions.</summary>
public static class WorldDataValidator
{
    /// <summary>New or missing inhabitants for 100,000 per year.</summary>
    private const int MostGrowth = 10_000;

    /// <summary>The simulation keeps sets of sea zones and straits as the bits of a number.</summary>
    private const int MaxSeaZones = 64;

    /// <summary>Returns normally only if the data can be used.</summary>
    /// <exception cref="WorldDataException">Lists every problem found.</exception>
    public static void Validate(WorldData world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var problems = new List<string>();
        var countries = Unique(world.Countries.Select(country => country.Id), "country", problems);
        var provinces = Unique(world.Provinces.Select(province => province.Id), "province", problems);
        var shapes = Unique(world.Geometries.Select(geometry => geometry.Province), "geometry", problems);

        problems.AddRange(provinces.Except(shapes).Select(id => $"{id} has no geometry."));
        problems.AddRange(shapes.Except(provinces).Select(id => $"Geometry for unknown province {id}."));
        problems.AddRange(world.Ownerships.Where(entry => !provinces.Contains(entry.Province))
            .Select(entry => $"Ownership of unknown province {entry.Province}."));
        problems.AddRange(world.Ownerships.Where(entry => !countries.Contains(entry.Country))
            .Select(entry => $"{entry.Province} belongs to unknown country {entry.Country}."));
        problems.AddRange(world.Ownerships.GroupBy(entry => (entry.Province, entry.ValidFrom))
            .Where(group => group.Count() > 1)
            .Select(group => $"{group.Key.Province} has several owners at {group.Key.ValidFrom}."));

        var ownedAtStart = world.Ownerships.Where(entry => entry.ValidFrom <= world.StartTime)
            .Select(entry => entry.Province).ToHashSet();
        problems.AddRange(provinces.Except(ownedAtStart).Select(id => $"{id} has no owner at the start."));
        foreach (var geometry in world.Geometries)
        {
            if (geometry.Polygons.Count == 0
                || geometry.Polygons.Any(polygon => polygon.Holes.Append(polygon.Shell).Any(ring => ring.Count < 3)))
            {
                problems.Add($"{geometry.Province} has an empty or degenerate shape.");
            }
        }

        problems.AddRange(world.Provinces.Where(province => province.Industry < 0 || province.Population < 0)
            .Select(province => $"{province.Id} has negative industry or population."));
        var owners = world.Ownerships.Where(entry => entry.ValidFrom <= world.StartTime)
            .GroupBy(entry => entry.Province)
            .ToDictionary(group => group.Key, group => group.MaxBy(entry => entry.ValidFrom)!.Country);
        var colonies = (world.Colonies ?? []).Select(colony => colony.Country).ToHashSet();
        foreach (var country in world.Countries)
        {
            if (colonies.Contains(country.Id))
            {
                continue;
            }

            if (!owners.TryGetValue(country.CapitalProvince, out var owner) || owner != country.Id)
            {
                problems.Add($"The capital province {country.CapitalProvince} does not belong to {country.Id}.");
            }

            if (country.Ai.Aggression is < 0 or > 100)
            {
                problems.Add($"The aggression of {country.Id} is not between 0 and 100.");
            }
        }

        problems.AddRange(world.Countries.Where(country => country.Economy == EconomyMode.War)
            .Select(country => $"{country.Id} begins with a war economy."));
        problems.AddRange(world.Provinces.Where(province => province.Formerly is { } former && provinces.Contains(former))
            .Select(province => $"{province.Id} was a part of {province.Formerly}, which still exists."));
        CheckPopulation(world, problems);
        CheckLand(world, provinces, problems);
        CheckSeas(world, provinces, problems);
        CheckGoods(world, problems);
        CheckDivisions(world, owners, problems);
        CheckTreaties(world, countries, problems);
        CheckTechnologies(world, countries, problems);
        CheckEvents(world, countries, problems);
        CheckFinance(world, countries, problems);
        CheckPolitics(world, problems);
        CheckColonies(world, countries, owners, problems);
        CheckDependencies(world, owners, problems);
        problems.AddRange(world.Goals
            .Where(goal => !countries.Contains(goal.Country) || !countries.Contains(goal.Target) || goal.Country == goal.Target)
            .Select(goal => $"{goal} needs two different known countries."));
        if (world.Order is { } order && (order.GreatPowers < 0 || order.From < world.StartTime))
        {
            problems.Add($"{order} needs a number of great powers and may not begin before the scenario.");
        }

        if (problems.Count > 0)
        {
            throw new WorldDataException($"Scenario '{world.ScenarioId}' is invalid:\n{string.Join('\n', problems)}");
        }
    }

    private static void CheckFinance(WorldData world, HashSet<CountryId> countries, List<string> problems)
    {
        if (world.Finance is not { } rules)
        {
            return;
        }

        if (rules.BaseInterest is < 0 or > 1000 || rules.DebtInterest is < 0 or > 1000 || rules.CrisisInterest is < 0 or > 1000
            || rules.CreditPercent is < 0 or > 1000 || rules.BankruptcyPercent <= rules.CreditPercent || rules.BankruptcyPercent > 10_000
            || rules.CrisisLoss is < 0 or > 90 || rules.CrisisChance is < 0 or > 10_000)
        {
            problems.Add($"{rules} has impossible numbers. A country has to be able to borrow all its credit without being bankrupt.");
        }

        Unique(rules.Starts.Select(start => start.Country), "country with finances", problems);
        problems.AddRange(rules.Starts
            .Where(start => !countries.Contains(start.Country)
                || start.DebtPercent < 0 || start.DebtPercent >= rules.BankruptcyPercent || start.Crisis is < 0 or > Finances.WorstCrisis)
            .Select(start => $"{start} needs a known country and possible numbers."));
    }

    private static void CheckPolitics(WorldData world, List<string> problems)
    {
        if (world.Politics is not { } rules)
        {
            return;
        }

        if (rules.ElectionMonths is < 1 or > 600 || rules.MostLoss is < 0 or > 90 || rules.UnrestLimit is < 0 or > Politics.Full || rules.DemocracyLimit is < 0 or > Politics.Full)
        {
            problems.Add("The rules for domestic politics have impossible numbers.");
        }

        var parties = Unique(rules.Parties.Select(party => party.Id), "party", problems);
        if (rules.Parties.All(party => party.IsRadical))
        {
            problems.Add("Without a movement that is not radical nobody could form a government.");
        }

        problems.AddRange(rules.Parties
            .Where(party => party.Name.Length == 0 || party.UsualSupport is < 0 or > Politics.Full || party.Aggression is < 0 or > 100
                || party.Form == GovernmentForm.Monarchy || (party.IsRadical && party.Form == GovernmentForm.Democracy)
                || party.Effects.Any(effect => effect.Percent is 0 or < -50 or > 50 || effect.Kind == ResearchEffectKind.Speed || effect.Kind.IsOnlyLearned())
                || party.Trend.Any(trend => trend.Percent is < 0 or > 1000)
                || party.Trend.Zip(party.Trend.Skip(1)).Any(pair => pair.First.Year >= pair.Second.Year))
            .Select(party => $"{party.Id} has impossible values."));
        if (!rules.Starts.Select(start => start.Country).Order().SequenceEqual(world.Countries.Select(country => country.Id).Order()))
        {
            problems.Add("Every country needs its domestic politics exactly once.");
        }

        problems.AddRange(rules.Starts
            .Where(start => !parties.Contains(start.Ruling) || start.Satisfaction is < 0 or > Politics.Full || start.ElectionMonths is < 0 or > 600
                || start.NextElection < world.StartTime || (start.NextElection is not null && start.Form != GovernmentForm.Democracy)
                || start.Support.Any(entry => !parties.Contains(entry.Party) || entry.Permille < 0)
                || start.Support.Sum(entry => entry.Permille) > Politics.Full
                || start.Names.Any(entry => !parties.Contains(entry.Party) || entry.Name.Length == 0))
            .Select(start => $"The domestic politics of {start.Country} contradict themselves."));
    }

    private static void CheckColonies(
        WorldData world, HashSet<CountryId> countries, Dictionary<ProvinceId, CountryId> owners, List<string> problems)
    {
        var colonies = world.Colonies ?? [];
        Unique(colonies.Select(colony => colony.Country), "colony", problems);
        Unique(colonies.SelectMany(colony => colony.Provinces), "province of a colony", problems);
        foreach (var colony in colonies)
        {
            if (!countries.Contains(colony.Country))
            {
                problems.Add($"The colony {colony.Country} is no known country.");
                continue;
            }

            var country = world.Countries.First(country => country.Id == colony.Country);
            if (!colony.Provinces.Contains(country.CapitalProvince) || colony.Provinces.Any(province => !owners.ContainsKey(province)))
            {
                problems.Add($"{colony.Country} needs known provinces with its capital {country.CapitalProvince} among them.");
            }

            if (owners.ContainsValue(colony.Country) || country.Playable)
            {
                problems.Add($"{colony.Country} is a colony, so it can neither own provinces nor be played at the start.");
            }

            if (colony.From < world.StartTime || colony.Until <= colony.From)
            {
                problems.Add($"The movement of {colony.Country} has to begin after the scenario and before it succeeds.");
            }
        }
    }

    private static void CheckDependencies(WorldData world, Dictionary<ProvinceId, CountryId> owners, List<string> problems)
    {
        var dependencies = world.Dependencies ?? [];
        var subjects = Unique(dependencies.Select(entry => entry.Subject), "dependent country", problems);
        problems.AddRange(dependencies
            .Where(entry => entry.Subject == entry.Overlord || subjects.Contains(entry.Overlord)
                || !owners.ContainsValue(entry.Subject) || !owners.ContainsValue(entry.Overlord)
                || entry.Autonomy is < 0 or >= Dependency.Full)
            .Select(entry => $"{entry} needs two countries of the start, of which the second one depends on nobody, and a possible autonomy."));
    }

    private static void CheckEvents(WorldData world, HashSet<CountryId> countries, List<string> problems)
    {
        if (world.Events is not { } rules)
        {
            return;
        }

        if (rules.DailyChance is < 0 or > 10_000 || rules.DecisionDays < 1)
        {
            problems.Add("The rules for events need a chance between 0 and 10000 and at least one day for decisions.");
        }

        var technologies = world.Technologies.Select(technology => technology.Id).ToHashSet();
        var definitions = Unique(rules.All.Select(entry => entry.Id), "event", problems);
        var followers = rules.All.Where(entry => entry.Trigger == EventTrigger.Decision).ToDictionary(entry => entry.Id);
        foreach (var entry in rules.All)
        {
            CheckEvent(entry);
        }

        void CheckEvent(WorldEventDefinition entry)
        {
            void Require(bool isTrue, string problem)
            {
                if (!isTrue)
                {
                    problems.Add($"{entry.Id} {problem}");
                }
            }

            Require(entry.Title.Length > 0 && entry.Text.Length > 0, "has no texts.");
            Require(entry.Importance is >= 0 and <= 100 && entry.PauseYears >= 0, "has impossible numbers.");
            Require(entry.Country is not { } own || countries.Contains(own), "happens in an unknown country.");
            Require(entry.PartnerCountry is not { } other || (countries.Contains(other) && entry.Partner == EventPartner.Named), "names a wrong other country.");
            Require(entry.Trigger != EventTrigger.Date || (entry.Country is not null && entry.From is not null), "needs a country and a date.");
            Require(entry.Trigger != EventTrigger.Chance || entry.Weight > 0, "can never happen.");
            Require(entry.Partner != EventPartner.Named || entry.PartnerCountry is not null || entry.Trigger == EventTrigger.Decision, "names no other country.");
            Require(!(entry.Until <= entry.From), "ends before it begins.");
            Require(
                entry.Conditions.All(condition => (condition.Kind == EventConditionKind.Knows) == (condition.Technology is not null)
                    && (condition.Technology is not { } technology || technologies.Contains(technology))),
                "needs a known technology for a condition.");
            CheckPlaceholders(entry.Title);
            CheckPlaceholders(entry.Text);

            // Without this, a poor country could not decide at all.
            Require(
                entry.Choices.Count == 0 || entry.Choices.Any(choice => choice.Weight > 0 && !choice.Effects.Any(effect =>
                    effect.Kind is EventEffectKind.War or EventEffectKind.Gift || (effect.Kind == EventEffectKind.Money && effect.Amount < 0))),
                "has no choice that is always possible.");
            foreach (var choice in entry.Choices)
            {
                Require(choice.Label.Length > 0 && choice.News.Length > 0 && choice.Weight >= 0, "has an incomplete choice.");
                CheckPlaceholders(choice.News);
                foreach (var effect in choice.Effects)
                {
                    CheckEffect(effect);
                }
            }

            void CheckPlaceholders(string text)
            {
                Require(entry.Partner != EventPartner.None || !text.Contains("{partner", StringComparison.Ordinal), "speaks of another country without having one.");
                Require(entry.Place != EventPlace.None || !text.Contains("{province}", StringComparison.Ordinal), "speaks of a province without having one.");
            }

            void CheckEffect(EventEffect effect)
            {
                Require(effect.Country is not { } target || (countries.Contains(target) && target != entry.Country), $"has an effect on a wrong country: {effect.Kind}.");
                Require(
                    effect.Kind switch
                    {
                        // Marches under way would not fit a changed speed.
                        EventEffectKind.Improvement => effect.Days > 0 && effect.Amount is > -80 and <= 100 && effect.Improves is { } kind and not ResearchEffectKind.Speed && !kind.IsOnlyLearned(),
                        EventEffectKind.Event => effect.Days >= 0 && effect.Next is { } next && definitions.Contains(next) && followers.ContainsKey(next),
                        EventEffectKind.Gift or EventEffectKind.Damage => effect.Amount > 0,
                        EventEffectKind.Population => effect.Amount is > -1000 and <= 1000,
                        EventEffectKind.Guarantee or EventEffectKind.War => true,
                        EventEffectKind.Government => effect.Party is { } party && world.Politics is { } politics && politics.Parties.Any(entry => entry.Id == party),
                        _ => effect.Amount != 0,
                    },
                    $"has an impossible effect: {effect.Kind}.");
                Require(
                    effect.Kind is not (EventEffectKind.Gift or EventEffectKind.Relation or EventEffectKind.Guarantee or EventEffectKind.War or EventEffectKind.Event)
                        || effect.Country is not null || entry.Partner != EventPartner.None,
                    $"has an effect on another country without naming one: {effect.Kind}.");
                Require(
                    effect.Kind is not (EventEffectKind.Population or EventEffectKind.Factories or EventEffectKind.Damage) || entry.Place != EventPlace.None,
                    $"has an effect on a province without having one: {effect.Kind}.");
            }
        }
    }

    private static void CheckLand(WorldData world, HashSet<ProvinceId> provinces, List<string> problems)
    {
        var terrains = Unique((world.Land?.Terrains ?? []).Select(terrain => terrain.Id), "terrain", problems);
        problems.AddRange(world.Provinces.Where(province => province.Terrain is { } terrain && !terrains.Contains(terrain))
            .Select(province => $"{province.Id} has unknown terrain {province.Terrain}."));
        problems.AddRange(world.Provinces.Where(province => province.Climate.Length is not (0 or 12) || province.Climate.Any(month => !"DMS".Contains(month)))
            .Select(province => $"The climate of {province.Id} needs D, M or S for every month."));
        problems.AddRange(world.Provinces
            .Where(province => province.Fortification < 0 || province.Fortification > (world.Land?.Fortification.MostLevels ?? 0))
            .Select(province => $"The fortifications of {province.Id} have an impossible level."));
        if (world.Land is not { } land)
        {
            return;
        }

        problems.AddRange(land.Terrains
            .Where(terrain => terrain.AttackPenalty is < 0 or > 100 || terrain.VehiclePenalty is < 0 or > 100 || terrain.MarchPercent < 100)
            .Select(terrain => $"{terrain.Id} needs penalties between 0 and 100 and may not make marches faster."));
        problems.AddRange(land.Weathers
            .Where(weather => weather.AttackPenalty is < 0 or > 100 || weather.MarchPercent < 100 || weather.RecoveryPercent is < 0 or > 100)
            .Select(weather => $"The weather {weather.Ground} needs shares between 0 and 100 and may not make marches faster."));
        problems.AddRange(land.Weathers.GroupBy(weather => weather.Ground).Where(group => group.Count() > 1)
            .Select(group => $"The weather {group.Key} is there several times."));
        problems.AddRange(land.Rivers
            .Where(river => !provinces.Contains(river.First) || !provinces.Contains(river.Second) || river.First.CompareTo(river.Second) >= 0)
            .Select(river => $"{river} needs two known provinces in order."));
        problems.AddRange(land.Rivers.GroupBy(river => river).Where(group => group.Count() > 1)
            .Select(group => $"{group.Key} is there several times."));
        if (land.RiverPenalty is < 0 or > 100 || land.Fortification is { MostLevels: < 0 } or { PenaltyPerLevel: < 0 or > 100 } or { Cost: <= 0 })
        {
            problems.Add("Rivers and fortifications need penalties between 0 and 100, and fortifications need a price.");
        }
    }

    private static void CheckPopulation(WorldData world, List<string> problems)
    {
        var regions = Unique(world.PopulationRegions.Select(region => region.Id), "population region", problems);
        problems.AddRange(world.Provinces.Where(province => province.Region is { } region && !regions.Contains(region))
            .Select(province => $"{province.Id} is in unknown population region {province.Region}."));
        foreach (var region in world.PopulationRegions)
        {
            if (region.Growth.Count == 0
                || region.Growth.Any(growth => growth.Rate is < -MostGrowth or > MostGrowth)
                || region.Growth.Zip(region.Growth.Skip(1)).Any(pair => pair.First.Year >= pair.Second.Year))
            {
                problems.Add($"{region.Id} needs a growth of at most {MostGrowth} per 100,000 for years in ascending order.");
            }
        }
    }

    private static void CheckSeas(WorldData world, HashSet<ProvinceId> provinces, List<string> problems)
    {
        var zones = Unique(world.Seas.Select(zone => zone.Id), "sea zone", problems);
        if (zones.Count > MaxSeaZones || world.Straits.Count > MaxSeaZones)
        {
            problems.Add($"There are {zones.Count} sea zones and {world.Straits.Count} straits, but only {MaxSeaZones} are possible.");
        }

        var links = world.Seas.SelectMany(zone => zone.Links.Select(link => (From: zone.Id, To: link))).ToHashSet();
        problems.AddRange(links.Where(link => link.From == link.To || !links.Contains((link.To, link.From)))
            .Select(link => $"The link from {link.From} to {link.To} does not lead to another zone and back."));
        foreach (var strait in world.Straits)
        {
            if (!links.Contains((strait.First, strait.Second)) || strait.Guards.Count == 0 || !strait.Guards.All(provinces.Contains))
            {
                problems.Add($"The strait between {strait.First} and {strait.Second} needs a link and known provinces.");
            }
        }

        foreach (var zone in world.Seas)
        {
            problems.AddRange(zone.Coasts.Where(coast => !provinces.Contains(coast)).Select(coast => $"{zone.Id} has unknown coast {coast}."));
            if (zone.Shapes.Count == 0 || zone.Shapes.Any(shape => shape.Shell.Count < 3))
            {
                problems.Add($"{zone.Id} has an empty or degenerate shape.");
            }
        }
    }

    private static void CheckGoods(WorldData world, List<string> problems)
    {
        var goods = Unique(world.Goods.Select(good => good.Id), "good", problems);
        var known = new HashSet<GoodId>();
        foreach (var good in world.Goods)
        {
            Check($"The recipe of {good.Id}", good.Inputs, known);
            known.Add(good.Id);
            if (good.Price < 0 || good.Work < 0 || (good.IsRaw && good.Work > 0) || (!good.IsRaw && good.Work == 0))
            {
                problems.Add($"{good.Id} needs a price of at least 0, and work only if it is made in factories.");
            }
        }

        var raw = world.Goods.Where(good => good.IsRaw).Select(good => good.Id).ToHashSet();
        foreach (var province in world.Provinces)
        {
            Check($"The ground of {province.Id}", province.Deposits, raw);
        }

        foreach (var type in world.UnitTypes)
        {
            Check($"The equipment of {type.Id}", type.Equipment, goods);
            Check($"The daily need of {type.Id}", type.DailyNeeds, goods);
        }

        Check("A factory", world.Factory.Materials, goods);
        if (world.Land?.Fortification is { } fortification)
        {
            Check("A fortification", fortification.Materials, goods);
        }

        if (world.Factory.Cost <= 0)
        {
            problems.Add("A factory needs a positive cost.");
        }

        void Check(string what, IReadOnlyList<GoodAmount> amounts, HashSet<GoodId> allowed)
        {
            problems.AddRange(amounts.Where(entry => !allowed.Contains(entry.Good) || entry.Amount <= 0)
                .Select(entry => $"{what} cannot contain {entry.Amount} of {entry.Good}."));
            Unique(amounts.Select(entry => entry.Good), $"good in {what}:", problems);
        }
    }

    private static void CheckDivisions(
        WorldData world, Dictionary<ProvinceId, CountryId> owners, List<string> problems)
    {
        var types = Unique(world.UnitTypes.Select(type => type.Id), "unit type", problems);
        problems.AddRange(world.UnitTypes
            .Where(type => type.KilometresPerDay <= 0 || type.Attack <= 0 || type.Defense <= 0 || type.Cost <= 0 || type.Soldiers < 0)
            .Select(type => $"{type.Id} needs a positive speed, attack, defense and cost, and no negative soldiers."));
        Unique(world.Divisions.Select(division => division.Id), "division", problems);
        foreach (var division in world.Divisions)
        {
            if (division.Id.Value <= 0)
            {
                problems.Add($"Division number {division.Id} is not positive.");
            }

            if (!types.Contains(division.Type))
            {
                problems.Add($"Division {division.Id} has unknown type {division.Type}.");
            }
            else if (world.UnitTypes.First(type => type.Id == division.Type).IsNaval != division.Location.IsSea)
            {
                problems.Add($"Division {division.Id} of type {division.Type} cannot be in {division.Location}.");
            }

            // Warships belong into a sea zone with a province of their own.
            ProvinceId[] places = division.Location.Province is { } province
                ? [province]
                : [.. world.Seas.Where(zone => zone.Id == division.Location.Zone).SelectMany(zone => zone.Coasts)];
            if (!places.Any(place => owners.TryGetValue(place, out var owner) && owner == division.Owner))
            {
                problems.Add($"Division {division.Id} stands in {division.Location}, which does not belong to {division.Owner}.");
            }
        }
    }

    private static void CheckTreaties(WorldData world, HashSet<CountryId> countries, List<string> problems)
    {
        for (var i = 0; i < world.Treaties.Count; i++)
        {
            var treaty = world.Treaties[i];
            if (!countries.Contains(treaty.First) || !countries.Contains(treaty.Second) || treaty.First == treaty.Second)
            {
                problems.Add($"{treaty} needs two different known countries.");
            }

            if (treaty.Until <= treaty.From)
            {
                problems.Add($"{treaty} ends before it begins.");
            }

            var isMutual = treaty.Kind != TreatyKind.Guarantee;
            if (world.Treaties.Take(i).Any(other => other.Kind == treaty.Kind
                && !(other.Until <= treaty.From) && !(treaty.Until <= other.From)
                && ((other.First, other.Second) == (treaty.First, treaty.Second)
                    || (isMutual && (other.Second, other.First) == (treaty.First, treaty.Second)))))
            {
                problems.Add($"{treaty} exists twice at the same time.");
            }
        }
    }

    private static void CheckTechnologies(WorldData world, HashSet<CountryId> countries, List<string> problems)
    {
        Unique(world.Technologies.Select(technology => technology.Id), "technology", problems);
        var (known, year) = (new HashSet<TechnologyId>(), int.MinValue);
        var national = new Dictionary<TechnologyId, HashSet<CountryId>>();
        foreach (var technology in world.Technologies)
        {
            if (technology.Year < year || technology.Year is < 1 or > 9999)
            {
                problems.Add($"{technology.Id} is not in the order of the years.");
            }

            if (technology.Cost <= 0)
            {
                problems.Add($"{technology.Id} needs a positive cost.");
            }

            problems.AddRange(technology.Requires.Where(required => !known.Contains(required))
                .Select(required => $"{technology.Id} requires {required}, which does not come before it."));
            problems.AddRange(technology.Effects
                .Where(effect => effect.Percent <= 0 || (effect.Units is not null && !effect.Kind.IsAboutUnits()))
                .Select(effect => $"{technology.Id} cannot have the effect {effect}."));

            // Whoever can research a technology must be able to research everything that leads to it.
            var origins = Unique(technology.Origins.Select(origin => origin.Country), $"origin of {technology.Id}:", problems);
            problems.AddRange(technology.Origins
                .Where(origin => !countries.Contains(origin.Country) || origin.Year < 1 || origin.Year > technology.Year)
                .Select(origin => $"{technology.Id} cannot come from {origin.Country} in {origin.Year}."));
            problems.AddRange(technology.Requires
                .Where(required => national.TryGetValue(required, out var owners) && !(technology.IsNational && origins.IsSubsetOf(owners)))
                .Select(required => $"{technology.Id} requires {required}, which is closed to some countries."));
            if (technology.IsNational)
            {
                national[technology.Id] = origins;
                if (origins.Count == 0)
                {
                    problems.Add($"{technology.Id} is national but comes from no country.");
                }
            }

            known.Add(technology.Id);
            year = technology.Year;
        }

        var types = world.UnitTypes.DistinctBy(type => type.Id).ToDictionary(type => type.Id);
        foreach (var type in world.UnitTypes)
        {
            if (type.Requires is { } required && !known.Contains(required))
            {
                problems.Add($"{type.Id} requires unknown technology {required}.");
            }

            if (type.IsAir ? type.Range <= 0 : type.Range != 0)
            {
                problems.Add($"{type.Id} needs a range if it flies, and none otherwise.");
            }

            if (type.Protection <= 0)
            {
                problems.Add($"{type.Id} needs a positive protection.");
            }

            // Following the successors has to come to an end.
            var seen = new HashSet<UnitTypeId> { type.Id };
            for (var next = type.Successor; next is { } id; next = types[id].Successor)
            {
                if (!types.TryGetValue(id, out var successor) || successor.IsNaval != type.IsNaval || successor.IsAir != type.IsAir || !seen.Add(id))
                {
                    problems.Add($"{type.Id} cannot be replaced by {id}.");
                    break;
                }
            }
        }
    }

    private static HashSet<T> Unique<T>(IEnumerable<T> ids, string kind, List<string> problems)
    {
        var seen = new HashSet<T>();
        foreach (var id in ids)
        {
            if (!seen.Add(id))
            {
                problems.Add($"Duplicate {kind} {id}.");
            }
        }

        return seen;
    }
}
