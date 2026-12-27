using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// The complete simulated world: time, countries, provinces and divisions. It changes only through ticks and commands,
/// so the same start with the same commands at the same hours always gives the same result. Not thread-safe.
/// </summary>
public sealed class GameSimulation
{
    private readonly string _scenarioId;
    private readonly ProvinceGraph _graph;
    private readonly SortedDictionary<DivisionId, Division> _divisions = [];
    private readonly List<GameEvent> _events = [];
    private readonly MovementSystem _movement;
    private readonly SimulationEngine _engine;
    private readonly DivisionId _nextDivision;

    /// <summary>Creates the world at the start of a scenario or continues a saved game.</summary>
    /// <param name="scenario">The scenario.</param>
    /// <param name="player">The country of the player.</param>
    /// <exception cref="ArgumentException">The country does not exist.</exception>
    public GameSimulation(WorldData scenario, CountryId player)
        : this(scenario, CreateStart(scenario, player))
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

        _scenarioId = scenario.ScenarioId;
        World = new WorldState(scenario, snapshot.Owners);
        World.GetCountry(snapshot.Player);
        Player = snapshot.Player;
        _graph = new ProvinceGraph([.. scenario.Geometries.OrderBy(geometry => geometry.Province)]);
        _nextDivision = snapshot.NextDivision;
        _movement = new MovementSystem(World, _graph, _divisions, _events);
        _engine = new SimulationEngine(snapshot.Time, [_movement]);
        var types = scenario.UnitTypes.ToDictionary(type => type.Id);
        foreach (var division in snapshot.Divisions)
        {
            Add(division, types);
        }
    }

    /// <summary>Countries, provinces and their owners.</summary>
    public WorldState World { get; }

    /// <summary>The country of the player.</summary>
    public CountryId Player { get; }

    /// <summary>The hour that the next tick will simulate.</summary>
    public GameTime CurrentTime => _engine.CurrentTime;

    /// <summary>All divisions, sorted by number.</summary>
    public IEnumerable<DivisionInfo> Divisions => _divisions.Values.Select(ToInfo);

    /// <summary>Runs up to <paramref name="ticks"/> hours. See <see cref="SimulationEngine.Advance"/>.</summary>
    /// <returns>The number of hours that passed.</returns>
    public int Advance(int ticks, CancellationToken cancellationToken = default) => _engine.Advance(ticks, cancellationToken);

    /// <summary>Carries out a command or rejects it without changing anything.</summary>
    public CommandResult Execute(GameCommand command) => command switch
    {
        MoveDivision move => Move(move),
        StopDivision stop => Stop(stop),
        _ => throw new ArgumentException($"Unknown command {command}.", nameof(command)),
    };

    /// <summary>Returns the events since the last call, oldest first.</summary>
    public IReadOnlyList<GameEvent> TakeEvents()
    {
        GameEvent[] events = [.. _events];
        _events.Clear();
        return events;
    }

    /// <summary>Copies everything that is needed to continue this game later.</summary>
    public GameSnapshot CreateSnapshot() => new(
        _scenarioId,
        CurrentTime,
        Player,
        [.. World.Provinces.Select((province, index) => new ProvinceOwner(province.Id, World.GetOwner(index)))],
        [.. _divisions.Values.Select(division => new DivisionSnapshot(
            division.Id,
            division.Name,
            division.ShortName,
            division.Type.Id,
            division.Owner,
            World.Provinces[division.Location].Id,
            [.. division.Path.Select(province => World.Provinces[province].Id)],
            division.StageHoursLeft))],
        _nextDivision);

    private static GameSnapshot CreateStart(WorldData scenario, CountryId player)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        return new GameSnapshot(
            scenario.ScenarioId,
            scenario.StartTime,
            player,
            WorldState.GetOwnersAtStart(scenario),
            [.. scenario.Divisions.Select(division => new DivisionSnapshot(
                division.Id, division.Name, division.ShortName, division.Type, division.Owner, division.Location, [], 0))],
            new DivisionId(scenario.Divisions.Select(division => division.Id.Value).DefaultIfEmpty().Max() + 1));
    }

    private void Add(DivisionSnapshot saved, Dictionary<UnitTypeId, UnitTypeDefinition> types)
    {
        if (!types.TryGetValue(saved.Type, out var type))
        {
            throw new ArgumentException($"Division {saved.Id} has unknown type {saved.Type}.", nameof(saved));
        }

        World.GetCountry(saved.Owner);
        var division = new Division(saved.Id, saved.Name, saved.ShortName, type, saved.Owner, World.IndexOf(saved.Location))
        {
            Path = new Queue<int>(saved.Path.Select(World.IndexOf)),
            StageHoursLeft = saved.StageHoursLeft,
        };

        var valid = saved.Id.Value > 0 && saved.Id < _nextDivision;
        var from = division.Location;
        foreach (var to in division.Path)
        {
            valid &= _graph.GetNeighbours(from).Any(link => link.Province == to);
            from = to;
        }

        valid &= division.Path.Count == 0
            ? saved.StageHoursLeft == 0
            : saved.StageHoursLeft > 0 && saved.StageHoursLeft <= StageHours(division);
        if (!valid || !_divisions.TryAdd(saved.Id, division))
        {
            throw new ArgumentException($"Division {saved.Id} contradicts itself.", nameof(saved));
        }
    }

    private CommandResult Move(MoveDivision command)
    {
        if (!TryGetOwn(command.Issuer, command.Division, out var division))
        {
            return CommandResult.NotYourDivision;
        }

        if (!World.TryGetIndex(command.Target, out var target))
        {
            return CommandResult.UnknownProvince;
        }

        if (!_movement.MayEnter(division.Owner, target))
        {
            return CommandResult.NoAccess;
        }

        var path = _graph.FindPath(division.Location, target, province => _movement.MayEnter(division.Owner, province));
        if (path is null)
        {
            return CommandResult.NoPath;
        }

        // Whoever keeps marching to the same neighbour does not start again.
        var keepsStage = division.Path.TryPeek(out var next) && path.Count > 0 && path[0] == next;
        division.Path = new Queue<int>(path);
        if (!keepsStage)
        {
            division.StageHoursLeft = StageHours(division);
        }

        return CommandResult.Accepted;
    }

    private CommandResult Stop(StopDivision command)
    {
        if (!TryGetOwn(command.Issuer, command.Division, out var division))
        {
            return CommandResult.NotYourDivision;
        }

        division.Path.Clear();
        division.StageHoursLeft = 0;
        return CommandResult.Accepted;
    }

    private bool TryGetOwn(
        CountryId issuer, DivisionId id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Division? division) =>
        _divisions.TryGetValue(id, out division) && division.Owner == issuer;

    private int StageHours(Division division) => division.Path.TryPeek(out var next)
        ? division.HoursFor(_graph.GetDistance(division.Location, next))
        : 0;

    private DivisionInfo ToInfo(Division division)
    {
        var hours = division.StageHoursLeft;
        var path = division.Path.ToArray();
        for (var i = 1; i < path.Length; i++)
        {
            hours += division.HoursFor(_graph.GetDistance(path[i - 1], path[i]));
        }

        return new DivisionInfo(
            division.Id,
            division.Name,
            division.ShortName,
            division.Type,
            division.Owner,
            World.Provinces[division.Location].Id,
            [.. path.Select(province => World.Provinces[province].Id)],
            StageHours(division),
            division.StageHoursLeft,
            hours);
    }
}
