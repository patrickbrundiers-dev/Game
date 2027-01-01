using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// The complete simulated world: time, countries, provinces, divisions, wars and production. It changes only through ticks
/// and commands, so the same start with the same commands at the same hours always gives the same result. Not thread-safe.
/// </summary>
public sealed class GameSimulation
{
    private readonly string _scenarioId;
    private readonly GameState _state;
    private readonly SimulationEngine _engine;
    private readonly CombatSystem _combat;
    private readonly AirSystem _air;
    private readonly PopulationSystem _population;
    private readonly EconomySystem _economy;
    private readonly SurrenderSystem _surrender;
    private readonly ResearchSystem _research;
    private readonly UnrestSystem _unrest;
    private readonly PoliticsSystem _politics;
    private readonly WorldOrder? _order;

    /// <summary>Creates the world at the start of a scenario or continues a saved game.</summary>
    /// <param name="scenario">The scenario.</param>
    /// <param name="player">The country of the player. The computer leads all others.</param>
    /// <param name="seed">Decides about everything that chance brings. The same number gives the same game.</param>
    /// <exception cref="ArgumentException">The country does not exist.</exception>
    public GameSimulation(WorldData scenario, CountryId player, long seed = 0)
        : this(scenario, CreateStart(scenario, player, seed))
    {
    }

    /// <summary>Continues a saved game.</summary>
    /// <exception cref="ArgumentException">The saved game does not fit the scenario.</exception>
    public GameSimulation(WorldData scenario, GameSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.ScenarioId != scenario.ScenarioId)
        {
            throw new ArgumentException(
                $"The game belongs to scenario {snapshot.ScenarioId}, not to {scenario.ScenarioId}.", nameof(snapshot));
        }

        var saved = snapshot;
        snapshot = SplitProvinces.Upgrade(scenario, saved);
        _scenarioId = scenario.ScenarioId;
        World = new WorldState(scenario, snapshot.Owners);
        World.GetCountry(snapshot.Player);
        Player = snapshot.Player;
        var catalog = new Catalog(scenario);
        var land = new LandMap(scenario, World);
        CountryResearch[] research = [.. World.Countries.Select(country => new CountryResearch(catalog.Technologies, country.Id))];
        var starts = scenario.Politics?.Starts.ToDictionary(start => start.Country);
        _state = new GameState(
            World,
            new ProvinceGraph([.. scenario.Geometries.OrderBy(geometry => geometry.Province)], scenario.Seas, land.GetEffort),
            land,
            new Diplomacy(World),
            catalog,
            research,
            [.. World.Countries.Select(_ => new CountryEconomy(catalog.Goods.Count))],
            [.. World.Countries.Select((country, i) => starts is null ? null : new CountryPolitics(scenario.Politics!, starts[country.Id], research[i]))],
            new EventBook(scenario.Events));
        snapshot = snapshot.LacksFleets ? AddFleets(scenario, snapshot) : snapshot;
        SnapshotReader.Restore(_state, snapshot, scenario.StartTime, hasNewBorders: !ReferenceEquals(saved.Owners, snapshot.Owners));
        if (snapshot.Dependencies is null)
        {
            AddDependencies(scenario, snapshot.Time);
        }

        if (snapshot.LacksAirForces)
        {
            AddAirForces(scenario);
        }

        _population = new PopulationSystem(_state, scenario);
        _state.Now = snapshot.Time;
        if (snapshot.Populations.Count == 0)
        {
            _population.Begin(scenario.StartTime);
        }

        _state.UpdateSeas();

        _combat = new CombatSystem(_state);
        _air = new AirSystem(_state, _combat);
        _economy = new EconomySystem(_state, _population);
        _surrender = new SurrenderSystem(_state);
        _research = new ResearchSystem(_state);
        _order = scenario.Order;
        _unrest = new UnrestSystem(_state, _order);
        _politics = new PoliticsSystem(_state);
        var strategy = new AiStrategy(_state, _order, Player, Execute);
        var navy = new AiNavy(_state, _combat, _order, Execute);
        _engine = new SimulationEngine(
            snapshot.Time,
            [
                new ClockSystem(_state),
                new DiplomacySystem(_state),
                new TransferSystem(_state, scenario),
                new EventSystem(_state, _order),
                new SeaSystem(_state),
                _combat,
                _air,
                new ConditionSystem(_state),
                new MovementSystem(_state),
                _surrender,
                _unrest,
                new DependencySystem(_state, _order),
                new SupportSystem(_state),
                new WishSystem(_state),
                _population,
                new NuclearSystem(_state),
                _economy,
                _politics,
                _research,
                new ArmyGroupSystem(_state, _combat),
                new AiSystem(
                    _state,
                    _economy,
                    new AiDiplomacy(_state, _surrender, strategy, scenario.Treaties, Player, Execute),
                    strategy,
                    navy,
                    new AiAirForce(_state, _air, Execute),
                    scenario.Goals,
                    _order,
                    new AiEmpires(_state, _surrender, _order, Execute),
                    new AiSupport(_state, _order, Execute),
                    new AiNuclear(_state, _surrender, _order, Execute),
                    new AiWishes(_state, _order, _economy, _surrender, navy, Execute),
                    Player,
                    Execute),
                new ActionSystem(_state.UpdateSeas),
            ]);
        _state.Now = snapshot.Time;
        _combat.FindBattles();
    }

    /// <summary>Countries, provinces and their owners.</summary>
    public WorldState World { get; }

    /// <summary>The country of the player.</summary>
    public CountryId Player { get; }

    /// <summary>The hour that the next tick will simulate.</summary>
    public GameTime CurrentTime => _engine.CurrentTime;

    /// <summary>All divisions, sorted by number.</summary>
    public IEnumerable<DivisionInfo> Divisions => _state.Divisions.Select(ToInfo);

    /// <summary>All army groups, sorted by number.</summary>
    public IEnumerable<ArmyGroupInfo> ArmyGroups => _state.ArmyGroups.Values.Select(group => new ArmyGroupInfo(
        group.Id,
        group.Owner,
        group.Number,
        group.Order,
        group.Target,
        _state.Divisions.Count(division => division.ArmyGroup == group.Id)));

    /// <summary>All battles of the last hour that go on, sorted by province.</summary>
    public IEnumerable<BattleInfo> Battles
    {
        get
        {
            foreach (var (province, attackers) in _combat.Attackers)
            {
                var defenders = _combat.DefendersOf(province, attackers);
                if (defenders.Count == 0 || attackers.Count == 0)
                {
                    continue;
                }

                // The share takes the tactics into account, and next to it stands how much they add.
                var situation = BattleSituation.Of(_state.Graph.IsSea(province), attackers, defenders.Count);
                var (plainAttack, plainDefense) = (0L, 0L);
                var (attack, defense) = (0L, 0L);
                foreach (var division in attackers)
                {
                    var power = Remaining(division, division.Attack);
                    plainAttack += power;
                    attack += power * (100 + situation.GetAttackBonus(division, attackers)) / 100;
                }

                foreach (var division in defenders)
                {
                    var power = Remaining(division, division.Defense);
                    plainDefense += power;
                    defense += power * (100 + situation.GetDefenseBonus(division, defenders)) / 100;
                }

                yield return new BattleInfo(
                    _state.GetPlaceId(province),
                    attackers[0].Owner,
                    defenders[0].Owner,
                    attackers.Count,
                    defenders.Count,
                    (int)(attack * 100 / Math.Max(1, attack + defense)),
                    Added(attack, plainAttack),
                    Added(defense, plainDefense));
            }

            static int Added(long power, long plain) => plain == 0 ? 0 : (int)(((power * 100) + (plain / 2)) / plain) - 100;

            long Remaining(Division division, int power) =>
                _combat.EffectivePower(division, power) * division.Organisation / DivisionCondition.Full;
        }
    }

    /// <summary>The attacks from the air on the last day. They are not saved.</summary>
    public IReadOnlyList<AirRaidInfo> AirRaids => _air.Raids;

    /// <summary>Runs up to <paramref name="ticks"/> hours. See <see cref="SimulationEngine.Advance"/>.</summary>
    /// <returns>The number of hours that passed.</returns>
    public int Advance(int ticks, CancellationToken cancellationToken = default) => _engine.Advance(ticks, cancellationToken);

    /// <summary>Carries out a command or rejects it without changing anything.</summary>
    public CommandResult Execute(GameCommand command)
    {
        var result = CommandHandler.Execute(_state, command, _order);
        if (result == CommandResult.Accepted && command is DeclareWar or AnswerOffer or CancelTreaty or SettlePeace or DecideEvent
            or ReleaseCountry or ReleaseSubject or BreakFree or SendVolunteers or RecallVolunteers)
        {
            _state.UpdateSeas();
        }

        return result;
    }

    /// <summary>Returns the events since the last call, oldest first.</summary>
    public IReadOnlyList<GameEvent> TakeEvents() => _state.TakeEvents();

    /// <summary>Every diplomatic step of the player towards a country that would be accepted now.</summary>
    public IEnumerable<GameCommand> GetDiplomaticOptions(CountryId target) => DiplomacyRules.OptionsOf(_state, Player, target);

    /// <summary>All proposals that wait for an answer of the player.</summary>
    public IEnumerable<DiplomaticOffer> OffersToPlayer => _state.Relations.Offers.Where(offer => offer.To == Player);

    /// <summary>All events about which the player has to decide, the most urgent first.</summary>
    public IEnumerable<EventInfo> EventsOfPlayer => _state.Events.Open.Values.Where(open => open.Country == Player)
        .OrderBy(open => open.Ends).ThenBy(open => open.Event)
        .Select(open =>
        {
            var definition = _state.Events.Get(open.Event);
            return new EventInfo(
                open,
                definition,
                [.. definition.Choices.Select((_, i) => EventRulebook.Check(_state, new DecideEvent(Player, open.Event, i)))],
                EventRulebook.GetDefault(_state, open),
                EventRulebook.GetIncome(_state, Player));
        });

    /// <summary>What events improve in a country for some time, in the order in which it began.</summary>
    public IEnumerable<TemporaryImprovement> GetTemporaryImprovements(CountryId country) =>
        _state.Events.Improvements.Where(improvement => improvement.Country == country);

    /// <summary>All news that is not forgotten, oldest first.</summary>
    public IReadOnlyList<NewsItem> News => _state.Events.News;

    /// <summary>All conquered countries about whose provinces the player has to decide, sorted by loser.</summary>
    public IEnumerable<PeaceConference> ConferencesOfPlayer => _state.Conferences.Values.Where(conference => conference.Victor == Player);

    /// <summary>Whether a decision about a conquered country would be accepted now.</summary>
    public CommandResult CheckPeace(SettlePeace command) => PeaceRules.Check(_state, command);

    /// <summary>Everyone to whom a conqueror can give provinces, sorted by ID.</summary>
    public IReadOnlyList<CountryId> GetRecipients(PeaceConference conference)
    {
        ArgumentNullException.ThrowIfNull(conference);
        return [.. PeaceRules.RecipientsOf(_state, conference)];
    }

    /// <summary>The provinces of a conference that can go back to the countries to which they belonged from the start.</summary>
    public IReadOnlyList<ProvinceAward> GetHomelands(PeaceConference conference)
    {
        ArgumentNullException.ThrowIfNull(conference);
        return [.. PeaceRules.FindHomelands(_state, conference)];
    }

    /// <summary>The most divisions that a country may have, or null if no peace limits it.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public int? GetArmyLimit(CountryId id) =>
        PeaceRules.IsDisarmed(_state, World.GetCountry(id).Id) ? PeaceRules.GetMostDivisions(_state, id) : null;

    /// <summary>All countries that still exist side by side, sorted by ID.</summary>
    public IReadOnlyList<CountryComparison> CompareCountries()
    {
        var provinces = new int[World.Countries.Count];
        for (var province = 0; province < World.Provinces.Count; province++)
        {
            provinces[World.GetOwnerIndex(province)]++;
        }

        return [.. World.Countries.Select((country, index) => (country.Id, Index: index)).Where(entry => provinces[entry.Index] > 0)
            .Select(entry =>
            {
                var army = _state.ArmyOf(entry.Id);
                var industry = _state.Industry[entry.Index];
                return new CountryComparison(
                    entry.Id,
                    provinces[entry.Index],
                    industry.Population,
                    industry.Industry,
                    army.Count(division => division.Type.IsLand),
                    army.Count(division => division.Type.IsNaval),
                    army.Count(division => division.Type.IsAir),
                    _state.PowerOf(entry.Id),
                    Enumerable.Range(0, _state.Catalog.Technologies.All.Count).Count(_state.Research[entry.Index].Knows),
                    _state.EnemiesOf(entry.Id).Count(),
                    FinanceSystem.GetDebtPercent(_state, entry.Index),
                    FinanceSystem.GetLoss(_state.Catalog.Finance, _state.Economies[entry.Index]),
                    _state.Politics[entry.Index]?.Satisfaction / 10);
            })];
    }

    /// <summary>All work in a division and its equipment, in thousandths of a factory day.</summary>
    /// <exception cref="KeyNotFoundException">There is no such unit type.</exception>
    public long GetWork(UnitTypeId type) => _state.Catalog.FullWorkOf(_state.Catalog.DivisionOf(type));

    /// <summary>All work in a factory and its materials, in thousandths of a factory day.</summary>
    public long FactoryWork =>
        _state.Catalog.FullWorkOf(_state.FactoryBillOf(_state.Research[World.IndexOf(Player)]));

    /// <summary>Research of a country.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public ResearchInfo GetResearch(CountryId id)
    {
        World.GetCountry(id);
        return _research.Describe(World.IndexOf(id));
    }

    /// <summary>Whether the player can raise a unit type now.</summary>
    /// <exception cref="KeyNotFoundException">There is no such unit type.</exception>
    public bool CanRaise(UnitTypeId type) =>
        _state.CanRaise(Player, _state.Catalog.UnitTypes[type]) && PeaceRules.Allows(_state, Player, _state.Catalog.UnitTypes[type]);

    /// <summary>Whether the player can order another factory in a province now.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public bool CanBuildFactory(ProvinceId id) =>
        CommandHandler.CheckSite(_state, Player, World.IndexOf(id)) == CommandResult.Accepted;

    /// <summary>All work in a level of fortifications and its materials, in thousandths of a factory day.</summary>
    public long FortificationWork =>
        _state.FortificationBillOf(_state.Research[World.IndexOf(Player)]) is { } bill ? _state.Catalog.FullWorkOf(bill) : 0;

    /// <summary>Whether the player can order better fortifications in a province now.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public bool CanFortify(ProvinceId id) =>
        CommandHandler.CheckFortification(_state, Player, World.IndexOf(id)) == CommandResult.Accepted;

    /// <summary>Whether two countries are at war.</summary>
    public bool IsAtWar(CountryId a, CountryId b) => _state.IsAtWar(a, b);

    /// <summary>What a country thinks of another one, and why.</summary>
    /// <exception cref="ArgumentException">One of the countries does not exist.</exception>
    public RelationInfo GetRelation(CountryId country, CountryId other) =>
        CreateBoard().Describe(World.GetCountry(country).Id, World.GetCountry(other).Id);

    /// <summary>What all other countries that still exist think of this one, the most hostile first.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public IReadOnlyList<RelationInfo> GetRelationsTo(CountryId country)
    {
        var board = CreateBoard();
        World.GetCountry(country);
        return [.. World.Countries.Where(other => other.Id != country && _state.IsAlive(other.Id))
            .Select(other => board.Describe(other.Id, country))
            .OrderBy(relation => relation.Points).ThenBy(relation => relation.Country)];
    }

    /// <summary>The great power that a country sees as its strongest opponent, if it is one itself.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public CountryId? GetRival(CountryId country) => CreateBoard().RivalOf(World.GetCountry(country).Id);

    /// <summary>All conquered countries and how restive they are, sorted by ID.</summary>
    public IEnumerable<UnrestInfo> Unrest => _unrest.Describe();

    /// <summary>Countries that depend on others, sorted by ID.</summary>
    public IEnumerable<Dependency> Dependencies => _state.Relations.Dependencies;

    /// <summary>Whether a step that founds or ends a dependency would be accepted now.</summary>
    /// <param name="command">A <see cref="ReleaseCountry"/>, <see cref="ReleaseSubject"/> or <see cref="BreakFree"/>.</param>
    /// <exception cref="ArgumentException">It is another command.</exception>
    public CommandResult CheckDependency(GameCommand command) => DependencyRules.Check(_state, command);

    /// <summary>Who helps whom in a war or a movement, sorted by supporter and recipient.</summary>
    public IEnumerable<SupportInfo> Supports => _state.Relations.Supports.Select(support => SupportRules.Describe(_state, support));

    /// <summary>Whether a step that begins, changes or ends support would be accepted now.</summary>
    /// <param name="command">A <see cref="SetSupport"/>, <see cref="SendVolunteers"/> or <see cref="RecallVolunteers"/>.</param>
    /// <exception cref="ArgumentException">It is another command.</exception>
    public CommandResult CheckSupport(GameCommand command) => SupportRules.Check(_state, command, _order);

    /// <summary>How many more divisions a country can send as volunteers.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public int GetFreeVolunteers(CountryId id) => SupportRules.GetFreeVolunteers(_state, World.GetCountry(id).Id);

    /// <summary>What the player and its allies have asked each other for, sorted by the two countries.</summary>
    public IEnumerable<AllyWish> WishesOfPlayer => _state.Wishes.All.Where(wish => wish.From == Player || wish.To == Player);

    /// <summary>Whether a wish, an answer or the end of an agreement would be accepted now.</summary>
    /// <param name="command">A <see cref="MakeWish"/>, <see cref="AnswerWish"/> or <see cref="CallOffLanding"/>.</param>
    /// <exception cref="ArgumentException">It is another command.</exception>
    public CommandResult CheckWish(GameCommand command) => WishRules.Check(_state, command, _order);

    /// <summary>The nuclear weapons of a country and what it can do with them.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public NuclearInfo GetNuclear(CountryId id) => NuclearRules.Describe(_state, World.GetCountry(id).Id);

    /// <summary>All countries with warheads, the most powerful first.</summary>
    public IEnumerable<NuclearForce> NuclearPowers => _state.Nuclear.Forces.Where(force => force.Warheads > 0)
        .OrderByDescending(force => force.Warheads).ThenBy(force => force.Country);

    /// <summary>How much soot in the sky hurts harvests and factories everywhere, in percent of the worst.</summary>
    public int NuclearWinterPercent => (_state.Nuclear.Winter + 5) / 10;

    /// <summary>The warheads that a country has to expect if it attacks another one.</summary>
    /// <exception cref="ArgumentException">One of the countries does not exist.</exception>
    public DeterrenceInfo GetDeterrence(CountryId target, CountryId attacker) =>
        NuclearRules.GetDeterrence(_state, World.GetCountry(target).Id, World.GetCountry(attacker).Id);

    /// <summary>Whether a step about nuclear weapons would be accepted now.</summary>
    /// <param name="command">A <see cref="SetNuclearProgram"/>, <see cref="SetRetaliation"/>, <see cref="ScrapWarheads"/> or <see cref="LaunchNuclearStrike"/>.</param>
    /// <exception cref="ArgumentException">It is another command.</exception>
    public CommandResult CheckNuclear(GameCommand command) => NuclearRules.Check(_state, command);

    /// <summary>The chance in percent that a warhead of a country gets through to a province.</summary>
    /// <exception cref="ArgumentException">There is no such country or province.</exception>
    public int GetStrikeChance(CountryId country, ProvinceId province) =>
        NuclearRules.GetChance(_state, World.GetCountry(country).Id, World.IndexOf(province));

    /// <summary>Whether a country has never existed until now.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public bool IsColony(CountryId id) => World.IsColony(World.IndexOf(World.GetCountry(id).Id));

    /// <summary>The countries whose provinces touch those of a country now, sorted by ID.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public IReadOnlyList<CountryId> GetNeighbours(CountryId id) =>
        _state.FindNeighbours(World.GetCountry(id).Id, _ => true);

    /// <summary>Current facts about a country.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public CountryInfo GetCountry(CountryId id)
    {
        var provinces = World.GetProvincesOf(id).ToArray();
        var army = _state.ArmyOf(id);
        return new CountryInfo(
            World.GetCountry(id),
            provinces.Length,
            provinces.Sum(province => (long)province.AreaSquareKilometres),
            army.Count(division => division.Type.IsLand),
            army.Count(division => division.Type.IsAir),
            army.Count(division => division.Type.IsNaval),
            _state.TransportsOf(id),
            _state.FreeTransportsOf(id),
            [.. _state.EnemiesOf(id)],
            _surrender.GetPercent(id),
            _economy.Describe(id),
            [.. _state.Relations.Treaties.Where(treaty => treaty.First == id || treaty.Second == id)],
            [.. _state.Relations.Duties.Where(duty => duty.Country == id || duty.To == id)],
            _politics.Describe(World.IndexOf(id)));
    }

    /// <summary>Current facts about a province.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public ProvinceInfo GetProvince(ProvinceId id)
    {
        var province = World.IndexOf(id);
        return new ProvinceInfo(
            World.Provinces[province],
            World.GetOwner(province),
            World.GetController(province),
            World.GetPopulation(province) / Catalog.Unit,
            _population.GetGrowth(province),
            World.GetIndustry(province),
            World.GetMaxIndustry(province),
            World.GetDamage(province) / 10,
            _state.CountWings(province),
            _state.WingsFor(province),
            _state.Land.GetTerrain(province),
            _state.Land.GetGround(province, CurrentTime),
            _state.Land.GetWeather(province, CurrentTime),
            World.GetFortification(province),
            _state.Land.MostLevels,
            100 - _state.Land.GetAttackPercent(province, province, hasVehicles: false, CurrentTime),
            [.. _state.Land.GetRivers(province).Select(other => World.Provinces[other].Id)],
            _state.Nuclear.Fallout[province] / 10);
    }

    /// <summary>Current facts about a sea zone, as the player sees it.</summary>
    /// <exception cref="ArgumentException">There is no such zone.</exception>
    public SeaZoneInfo GetSeaZone(SeaZoneId id)
    {
        var place = _state.IndexOf(id);
        var (zone, player) = (_state.Graph.ToZone(place), World.IndexOf(Player));
        var ships = _state.DivisionsIn(place).Where(division => division.Type.IsNaval).ToArray();
        var closed = _state.Graph.GetSeaLinks(zone) & ~_state.Seas.LinksFor(player, zone);
        return new SeaZoneInfo(
            World.Seas[zone],
            ships.Count(ship => ship.Owner == Player || _state.IsAllied(Player, ship.Owner)),
            ships.Count(ship => _state.IsAtWar(Player, ship.Owner)),
            (_state.Seas.BlockedFor(player) & (1UL << zone)) != 0,
            [.. World.Seas.Where((_, i) => (closed & (1UL << i)) != 0).Select(other => other.Id)]);
    }

    /// <summary>Copies everything that is needed to continue this game later.</summary>
    public GameSnapshot CreateSnapshot() => new(
        _scenarioId,
        CurrentTime,
        Player,
        [.. World.Provinces.Select((province, index) =>
            new ProvinceOwner(province.Id, World.GetOwner(index), World.GetController(index)))],
        [.. _state.Divisions.Select(division => new DivisionSnapshot(
            division.Id,
            division.Name,
            division.ShortName,
            division.Type.Id,
            division.Owner,
            _state.GetPlaceId(division.Location),
            [.. division.Path.Select(_state.GetPlaceId)],
            division.StageHoursLeft,
            division.Strength,
            division.Organisation,
            division.IsRetreating,
            division.ArmyGroup,
            division.Mission,
            division.Origin))],
        _state.NextDivision,
        [.. _state.Relations.Wars],
        [.. _state.ArmyGroups.Values.Select(group =>
            new ArmyGroupSnapshot(group.Id, group.Owner, group.Number, group.Order, group.Target))],
        _state.NextArmyGroup,
        [.. World.Countries.Select((country, index) => ToSnapshot(country.Id, _state.Economies[index]))],
        [.. _state.Relations.Treaties],
        [.. _state.Relations.Offers],
        [.. World.Provinces.Select((province, index) => (Province: province, Count: World.GetIndustry(index)))
            .Where(entry => entry.Count != entry.Province.Industry)
            .Select(entry => new ProvinceFactories(entry.Province.Id, entry.Count))],
        [.. World.Countries.Select((country, index) => ToSnapshot(country.Id, _state.Research[index]))],
        [.. _state.Memories.All],
        [.. World.Countries.Select((country, index) => new Unrest(country.Id, _state.Unrest[index])).Where(entry => entry.Points > 0)],
        [.. World.Provinces.Select((province, index) => new ProvinceDamage(province.Id, World.GetDamage(index))).Where(entry => entry.Permille > 0)],
        [.. World.Provinces.Select((province, index) => new ProvincePopulation(province.Id, World.GetPopulation(index)))],
        [.. World.Provinces.Select((province, index) => (Province: province, Level: World.GetFortification(index)))
            .Where(entry => entry.Level != entry.Province.Fortification)
            .Select(entry => new ProvinceFortification(entry.Province.Id, entry.Level))],
        [.. _state.Conferences.Values],
        [.. _state.Relations.Duties],
        new EventSnapshot(
            _state.Events.Random,
            [.. _state.Events.Open.Values],
            [.. _state.Events.Planned],
            [.. _state.Events.Past.Select(entry => new PastEvent(entry.Key.Event, entry.Key.Country, entry.Value))],
            [.. _state.Events.Improvements],
            [.. _state.Events.News]),
        Politics: _state.Catalog.Politics is null ? null : [.. World.Countries.Select((_, i) => PoliticsSystem.ToSnapshot(_state, i)!)],
        Founded: [.. World.Countries.Select((country, i) => (country.Id, Since: World.GetFounded(i))).Where(entry => entry.Since is not null)
            .Select(entry => new FoundedCountry(entry.Id, entry.Since!.Value))],
        Dependencies: [.. _state.Relations.Dependencies],
        Supports: [.. _state.Relations.Supports],
        Wishes: [.. _state.Wishes.All],
        Nuclear: _state.Nuclear.ToSnapshot());

    private RelationBoard CreateBoard() => new(_state, _order);

    /// <summary>Games from before there were ships get the fleets of the scenario, except for countries that no longer exist.</summary>
    private static GameSnapshot AddFleets(WorldData scenario, GameSnapshot snapshot)
    {
        var naval = scenario.UnitTypes.Where(type => type.IsNaval).Select(type => type.Id).ToHashSet();
        var alive = snapshot.Owners.Select(entry => entry.Country).ToHashSet();
        var next = snapshot.NextDivision.Value;
        return snapshot with
        {
            Divisions =
            [
                .. snapshot.Divisions,
                .. scenario.Divisions.Where(division => naval.Contains(division.Type) && alive.Contains(division.Owner))
                    .Select(division => new DivisionSnapshot(
                        new(next++), division.Name, division.ShortName, division.Type, division.Owner, division.Location, [], 0)),
            ],
            NextDivision = new(next),
        };
    }

    /// <summary>
    /// Games from before there were aircraft get those of the scenario, with the equipment that is usual by now. Countries that
    /// do not hold the airfields any more get nothing.
    /// </summary>
    private void AddAirForces(WorldData scenario)
    {
        foreach (var definition in scenario.Divisions)
        {
            var type = _state.Catalog.UnitTypes[definition.Type];
            var place = _state.IndexOf(definition.Location);
            if (!type.IsAir || World.GetController(place) != definition.Owner)
            {
                continue;
            }

            var wing = new Division(
                _state.NextDivision, definition.Name, definition.ShortName, type, definition.Owner, place, _state.Research[World.IndexOf(definition.Owner)]);
            while (wing.Type.Successor is { } id && _state.Catalog.UnitTypes[id] is var next && _state.CanRaise(wing.Owner, next))
            {
                wing.Equip(next);
            }

            _state.TryAdd(wing);
            _state.NextDivision = new DivisionId(_state.NextDivision.Value + 1);
        }
    }

    private ResearchSnapshot ToSnapshot(CountryId country, CountryResearch research)
    {
        var all = _state.Catalog.Technologies.All;
        return new ResearchSnapshot(
            country,
            research.IsAutomatic,
            [.. all.Where((_, i) => research.Knows(i)).Select(technology => technology.Id).Order()],
            [.. all.Select((technology, i) => new TechnologyProgress(technology.Id, research.Progress[i]))
                .Where(entry => entry.Points > 0).OrderBy(entry => entry.Technology)],
            [.. research.Queue.Select(technology => all[technology].Id)]);
    }

    private EconomySnapshot ToSnapshot(CountryId country, CountryEconomy economy) => new(
        country,
        economy.FormedDivisions,
        economy.Mode,
        economy.ModeSince,
        economy.ConstructionPercent,
        economy.Money,
        economy.Fallen,
        economy.LacksFuel,
        economy.ModernisationPercent,
        economy.ModernisationWork,
        [.. economy.Queue],
        [.. economy.Construction],
        [.. _state.Catalog.Goods.Select((good, i) => new GoodSnapshot(
            good.Id, economy.Stock[i], economy.Usage[i], economy.MayImport[i], economy.MayExport[i]))],
        economy.Spending,
        economy.Mourned,
        economy.Finances);

    private static GameSnapshot CreateStart(WorldData scenario, CountryId player, long seed)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        var missions = scenario.UnitTypes.ToDictionary(type => type.Id, type => type.UsualMission);
        return new GameSnapshot(
            scenario.ScenarioId,
            scenario.StartTime,
            player,
            WorldState.GetOwnersAtStart(scenario),
            [.. scenario.Divisions.Select(division => new DivisionSnapshot(
                division.Id, division.Name, division.ShortName, division.Type, division.Owner, division.Location, [], 0, Mission: missions[division.Type]))],
            new DivisionId(scenario.Divisions.Select(division => division.Id.Value).DefaultIfEmpty().Max() + 1),
            [],
            [],
            new ArmyGroupId(1),
            [],
            [.. scenario.Treaties
                .Where(treaty => treaty.From <= scenario.StartTime && !(treaty.Until <= scenario.StartTime))
                .Select(treaty => Diplomacy.Normalize(new Treaty(treaty.Kind, treaty.First, treaty.Second, treaty.Until)))],
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            new EventSnapshot(seed, [], [], [], [], []));
    }

    /// <summary>New games and those from before there were dependencies get those of the scenario, as far as both countries live in peace.</summary>
    private void AddDependencies(WorldData scenario, GameTime now)
    {
        foreach (var plan in scenario.Dependencies ?? [])
        {
            if (_state.IsAlive(plan.Subject) && _state.IsAlive(plan.Overlord) && !_state.IsAtWar(plan.Subject, plan.Overlord))
            {
                var dependency = new Dependency(plan.Subject, plan.Overlord, now, plan.Autonomy);
                _state.Relations.Set(dependency);
                _state.Relations.TryAdd(DependencyRules.AllianceOf(dependency));
            }
        }
    }

    private DivisionInfo ToInfo(Division division)
    {
        var hours = division.StageHoursLeft;
        var path = division.Path.ToArray();
        for (var i = 1; i < path.Length; i++)
        {
            hours += _state.StageHours(division, path[i - 1], path[i]);
        }

        return new DivisionInfo(
            division.Id,
            division.Name,
            division.ShortName,
            division.Type,
            division.Owner,
            _state.GetPlaceId(division.Location),
            [.. path.Select(_state.GetPlaceId)],
            _state.StageHours(division),
            division.StageHoursLeft,
            hours,
            division.Strength,
            division.Organisation,
            _state.GetSupply(division),
            division.IsFighting,
            division.IsRetreating,
            division.ArmyGroup,
            division.Attack / 100,
            division.Defense / 100,
            division.KilometresPerDay,
            division.Mission,
            division.Origin);
    }

    /// <summary>Runs last, so that a loaded game sees the same sea as the running one.</summary>
    private sealed class ActionSystem(Action action) : ISimulationSystem
    {
        public void Tick(GameTime time) => action();
    }

    /// <summary>Runs first, so that all events of a tick carry the hour at which its results become visible.</summary>
    private sealed class ClockSystem(GameState state) : ISimulationSystem
    {
        public void Tick(GameTime time) =>
            state.Now = time < GameTime.End ? new GameTime(time.HoursSinceStart + 1) : time;
    }
}
