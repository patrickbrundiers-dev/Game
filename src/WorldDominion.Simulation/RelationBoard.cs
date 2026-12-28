using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// What countries think of each other at one moment. Everything follows from the state, so nothing of it is saved,
/// and it has to be made anew whenever the state may have changed.
/// </summary>
internal sealed class RelationBoard
{
    /// <summary>A factory counts as much as this many provinces, as in <see cref="SurrenderSystem"/>.</summary>
    private const int FactoryWeight = 10;

    /// <summary>A great power sees a rival only in countries with this share of its own industry.</summary>
    private const int RivalPercent = 40;

    /// <summary>Nobody sees a rival in a country it likes at least this much.</summary>
    private const int FriendlyPoints = 30;

    private const int Limit = 100;

    /// <summary>What governments think of each other because of what they believe in.</summary>
    private const int SameRadicals = 15;
    private const int OppositeRadicals = -20;
    private const int RadicalAndOthers = -10;
    private const int Democracies = 10;

    private readonly GameState _state;
    private readonly int _countries;

    /// <summary>Weight of the homeland of every country that others own: [homeland][owner]. Rows exist only where they are needed,
    /// because a board is made every hour and one large table each time would keep the garbage collector busy.</summary>
    private readonly long[]?[] _held;
    private readonly long[] _homes;
    private readonly long[] _foreign;
    private readonly long _world;
    private readonly CountryId?[] _rivals;
    private readonly int?[]?[] _points;
    private readonly bool[] _isAlive;

    public RelationBoard(GameState state, WorldOrder? order)
    {
        _state = state;
        var world = state.World;
        _countries = world.Countries.Count;
        _points = new int?[_countries][];
        (_held, _homes, _foreign) = (new long[_countries][], new long[_countries], new long[_countries]);
        _isAlive = new bool[_countries];
        for (var province = 0; province < world.Provinces.Count; province++)
        {
            var (home, owner, weight) = (world.GetHomeIndex(province), world.GetOwnerIndex(province), 1L + (world.GetIndustry(province) * FactoryWeight));
            _homes[home] += weight;
            _world += weight;
            _isAlive[owner] = true;
            if (home != owner)
            {
                (_held[home] ??= new long[_countries])[owner] += weight;
                _foreign[owner] += weight;
            }
        }

        _rivals = new CountryId?[_countries];
        if (order is not null && state.Now >= order.From)
        {
            int[] powers = [.. Enumerable.Range(0, _countries).Where(country => _isAlive[country])
                .OrderByDescending(country => state.Industry[country].Industry).ThenBy(country => country).Take(order.GreatPowers)];
            var most = Math.Max(1, state.Industry[powers.FirstOrDefault()].Industry);
            foreach (var power in powers)
            {
                _rivals[power] = powers
                    .Where(other => other != power
                        && state.Industry[other].Industry * 100 >= state.Industry[power].Industry * RivalPercent)
                    .Select(other => (Country: other, Points: GetHistory(power, other).Sum(reason => reason.Points)))
                    .Where(other => other.Points < FriendlyPoints)
                    .OrderByDescending(other => ((long)state.Industry[other.Country].Industry * 100 / most) - other.Points)
                    .ThenBy(other => other.Country)
                    .Select(other => (CountryId?)world.Countries[other.Country].Id)
                    .FirstOrDefault();
            }
        }
    }

    /// <summary>Whether a country still has provinces.</summary>
    public bool IsAlive(CountryId country) => _isAlive[_state.World.IndexOf(country)];

    /// <summary>Whether a country owns a part of the homeland of another one.</summary>
    public bool HoldsHomeland(CountryId owner, CountryId of) =>
        GetHeld(_state.World.IndexOf(of), _state.World.IndexOf(owner)) > 0;

    /// <summary>The strongest opponent of a great power. Other countries have none.</summary>
    public CountryId? RivalOf(CountryId country) => _rivals[_state.World.IndexOf(country)];

    /// <summary>How much of the owner's land is the homeland of others, in percent.</summary>
    public int GetForeignPercent(CountryId owner)
    {
        var index = _state.World.IndexOf(owner);
        var own = _homes[index] + _foreign[index];
        own -= _held[index]?.Sum() ?? 0;

        return own <= 0 ? 0 : (int)(_foreign[index] * 100 / own);
    }

    public int GetPoints(CountryId country, CountryId other) => GetPoints(_state.World.IndexOf(country), _state.World.IndexOf(other));

    /// <summary>The same by the numbers of the countries.</summary>
    public int GetPoints(int country, int other)
    {
        ref var known = ref (_points[country] ??= new int?[_countries])[other];
        if (known is null)
        {
            var points = 0;
            foreach (var reason in GetReasons(country, other))
            {
                points += reason.Points;
            }

            known = Math.Clamp(points, -Limit, Limit);
        }

        return known.Value;
    }

    public RelationInfo Describe(CountryId country, CountryId other) => new(
        country,
        other,
        GetPoints(country, other),
        [.. GetReasons(_state.World.IndexOf(country), _state.World.IndexOf(other))
            .OrderByDescending(reason => Math.Abs(reason.Points)).ThenBy(reason => reason.Kind)]);

    /// <summary>What spoils a relation most. War itself does not count.</summary>
    public RelationReasonKind? GetWorstReason(CountryId country, CountryId other) =>
        GetReasons(_state.World.IndexOf(country), _state.World.IndexOf(other))
            .Where(reason => reason.Points < 0 && reason.Kind != RelationReasonKind.War)
            .OrderBy(reason => reason.Points).ThenBy(reason => reason.Kind)
            .Select(reason => (RelationReasonKind?)reason.Kind).FirstOrDefault();

    private long GetHeld(int home, int owner) => _held[home]?[owner] ?? 0;

    private IEnumerable<RelationReason> GetReasons(int country, int other)
    {
        foreach (var reason in GetHistory(country, other))
        {
            yield return reason;
        }

        var relations = _state.Relations;
        if (relations.IsAtWar(country, other))
        {
            yield return new(RelationReasonKind.War, -Limit);
        }

        if (relations.IsAllied(country, other))
        {
            yield return new(RelationReasonKind.Alliance, 40);
        }
        else if (relations.HaveTreaty(country, other))
        {
            yield return new(RelationReasonKind.Treaty, 10);
        }

        if (relations.HaveCommonEnemy(country, other))
        {
            yield return new(RelationReasonKind.CommonEnemy, 25);
        }

        if (GetIdeology(country, other) is not 0 and var points)
        {
            yield return new(RelationReasonKind.Ideology, points);
        }

        var (own, theirs) = (_rivals[country], _rivals[other]);
        if (own is { } rival && _state.World.IndexOf(rival) == other)
        {
            yield return new(RelationReasonKind.Rival, -45);
        }
        else if (own is not null && own == theirs)
        {
            yield return new(RelationReasonKind.CommonRival, 20);
        }
    }

    /// <summary>Radicals like their own kind and nobody else, and democracies feel close to each other.</summary>
    private int GetIdeology(int country, int other)
    {
        if (_state.Catalog.Politics is not { } rules || _state.Politics[country] is not { } own || _state.Politics[other] is not { } theirs)
        {
            return 0;
        }

        var (isRadical, isOtherRadical) = (rules.Parties[own.Ruling].IsRadical, rules.Parties[theirs.Ruling].IsRadical);
        return isRadical || isOtherRadical
            ? own.Ruling == theirs.Ruling ? SameRadicals : isRadical && isOtherRadical ? OppositeRadicals : RadicalAndOthers
            : own.Form == GovernmentForm.Democracy && theirs.Form == GovernmentForm.Democracy ? Democracies : 0;
    }

    /// <summary>The reasons that follow from the past, without those that follow from treaties and rivals.</summary>
    private IEnumerable<RelationReason> GetHistory(int own, int theirs)
    {
        var held = GetHeld(own, theirs);
        if (held > 0)
        {
            yield return new(RelationReasonKind.HoldsHomeland, -(int)(20 + (held * 40 / _homes[own])));
        }

        var conquests = (_foreign[theirs] - held) * 100 / Math.Max(1, _world);
        if (conquests > 0)
        {
            yield return new(RelationReasonKind.Conqueror, -(int)Math.Min(35, conquests * 2));
        }

        foreach (var kind in MemoryBook.Kinds)
        {
            if (_state.Memories.Find(own, theirs, kind) is { } since)
            {
                var (reason, most) = kind switch
                {
                    MemoryKind.Attacked => (RelationReasonKind.Attacked, -60),
                    MemoryKind.Conquered => (RelationReasonKind.Conquered, -70),
                    MemoryKind.Helped => (RelationReasonKind.Helped, 45),
                    MemoryKind.BrokenTreaty => (RelationReasonKind.BrokenTreaty, -30),
                    MemoryKind.Favoured => (RelationReasonKind.Favoured, 20),
                    MemoryKind.Meddled => (RelationReasonKind.Meddled, -30),
                    MemoryKind.Devastated => (RelationReasonKind.Devastated, -90),
                    MemoryKind.Appalled => (RelationReasonKind.Appalled, -50),
                    MemoryKind.Offended => (RelationReasonKind.Offended, -20),
                    _ => (RelationReasonKind.Fought, -15),
                };
                var points = (int)(most * MemoryBook.GetFreshness(kind, since, _state.Now) / 1000);
                if (points != 0)
                {
                    yield return new(reason, points);
                }
            }
        }
    }
}
