using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>What it means to depend on another country, how it begins and how it ends.</summary>
internal static class DependencyRules
{
    /// <summary>Autonomy of a country that was beaten in a war, and of a colony that gets a government of its own.</summary>
    public const int AutonomyAfterDefeat = 100;
    private const int AutonomyAfterRelease = 300;

    /// <summary>From this unrest on, the people want a country that depends on nobody.</summary>
    private const int MostUnrest = 600;

    /// <summary>Makes a country depend on another one. It leaves its own treaties, and those who depended on it are free.</summary>
    public static void Begin(GameState state, CountryId subject, CountryId overlord, int autonomy)
    {
        foreach (var other in state.Relations.Dependencies.Where(other => other.Overlord == subject || other.Subject == subject).ToArray())
        {
            End(state, other, DependencyEnd.Fallen);
        }

        foreach (var treaty in state.Relations.Treaties
            .Where(treaty => (treaty.First == subject || treaty.Second == subject) && treaty.Kind != TreatyKind.NonAggression)
            .ToArray())
        {
            DiplomacyRules.End(state, treaty.Kind, treaty.First, treaty.Second);
        }

        var dependency = new Dependency(subject, overlord, state.Now, autonomy);
        state.Relations.Remove(TreatyKind.NonAggression, subject, overlord);
        state.Relations.Set(dependency);
        state.Relations.TryAdd(AllianceOf(dependency));
        state.ForgetAllSupply();
        state.Report(new DependencyBegan(state.Now, dependency));
        FollowOverlords(state);
    }

    /// <summary>The alliance that belongs to every dependency.</summary>
    public static Treaty AllianceOf(Dependency dependency) =>
        Diplomacy.Normalize(new Treaty(TreatyKind.Alliance, dependency.Subject, dependency.Overlord, null));

    /// <summary>Ends a dependency. Whoever parts in peace stays an ally until the common wars are over.</summary>
    public static void End(GameState state, Dependency dependency, DependencyEnd reason)
    {
        var (subject, overlord) = (dependency.Subject, dependency.Overlord);
        state.Relations.Remove(dependency);
        var isAtWar = state.EnemiesOf(subject).Intersect(state.EnemiesOf(overlord)).Any();
        if (reason is DependencyEnd.Broken || !isAtWar)
        {
            DiplomacyRules.End(state, TreatyKind.Alliance, subject, overlord);
            DiplomacyRules.PromisePeace(state, subject, overlord, reason == DependencyEnd.Broken ? NoticeDays : Independence.PeaceDays);
        }

        var memory = reason switch
        {
            DependencyEnd.Released => new Memory(subject, overlord, MemoryKind.Favoured, state.Now),
            DependencyEnd.Broken => new Memory(overlord, subject, MemoryKind.BrokenTreaty, state.Now),
            _ => (Memory?)null,
        };
        if (memory is { } remembered)
        {
            state.Memories.Add(remembered);
        }

        state.Report(new DependencyEnded(state.Now, dependency, reason));
    }

    /// <summary>After a break the former overlord may attack once this time is over.</summary>
    private const int NoticeDays = 90;

    /// <summary>Ends every dependency of a country that gives up.</summary>
    public static void Forget(GameState state, CountryId loser)
    {
        foreach (var dependency in state.Relations.Dependencies
            .Where(dependency => dependency.Overlord == loser || dependency.Subject == loser).ToArray())
        {
            state.Relations.Remove(dependency);
            state.Report(new DependencyEnded(state.Now, dependency, DependencyEnd.Fallen));
        }
    }

    /// <summary>Whoever depends on a country fights against all its enemies.</summary>
    public static void FollowOverlords(GameState state)
    {
        foreach (var (subject, overlord, _, _) in state.Relations.Dependencies.ToArray())
        {
            foreach (var enemy in state.EnemiesOf(overlord).Where(enemy => enemy != subject && !state.IsAtWar(subject, enemy)).ToArray())
            {
                state.Relations.AddWar(subject, enemy, state.Now);
                state.Report(new WarJoined(state.Now, subject, overlord, enemy));
            }
        }
    }

    /// <summary>Whether somebody else decides about war and peace of a country with another one.</summary>
    public static bool IsBoundTo(GameState state, CountryId country, CountryId other) =>
        state.Relations.FindDependency(country) is { } dependency && state.IsAtWar(dependency.Overlord, other);

    public static CommandResult Check(GameState state, GameCommand command) => command switch
    {
        ReleaseCountry release => CheckRelease(state, release),
        ReleaseSubject release => state.Relations.FindDependency(release.Subject)?.Overlord == release.Issuer
            ? CommandResult.Accepted
            : CommandResult.NotYourSubject,
        BreakFree broken => state.Relations.FindDependency(broken.Issuer) is not { } dependency ? CommandResult.NoSuchTreaty
            : dependency.Autonomy < Dependency.Breakable ? CommandResult.TooLittleAutonomy
            : CommandResult.Accepted,
        _ => throw new ArgumentException($"{command} has nothing to do with dependencies.", nameof(command)),
    };

    public static CommandResult Execute(GameState state, GameCommand command)
    {
        var check = Check(state, command);
        if (check != CommandResult.Accepted)
        {
            return check;
        }

        switch (command)
        {
            case ReleaseCountry release:
                Release(state, release);
                break;
            case ReleaseSubject release:
                End(state, state.Relations.FindDependency(release.Subject)!.Value, DependencyEnd.Released);
                break;
            default:
                End(state, state.Relations.FindDependency(command.Issuer)!.Value, DependencyEnd.Broken);
                break;
        }

        return CommandResult.Accepted;
    }

    /// <summary>What a country gets when its ruler lets it go: its homeland as far as the ruler owns it and nobody else holds it.</summary>
    public static List<int> FindProvinces(GameState state, int country, CountryId ruler) =>
        [.. Enumerable.Range(0, state.World.Provinces.Count).Where(province => state.World.IsHomeOf(province, country)
            && state.World.GetOwner(province) == ruler && state.World.GetController(province) == ruler)];

    /// <summary>Lets a country come into being or return.</summary>
    /// <param name="state">The state.</param>
    /// <param name="country">The number of the country.</param>
    /// <param name="ruler">Who ruled it until now.</param>
    /// <param name="provinces">Its provinces, with that of the capital.</param>
    /// <param name="isReleased">Whether the ruler lets it go. Otherwise it frees itself.</param>
    /// <param name="overlord">On whom it depends, if on anybody.</param>
    public static void Free(GameState state, int country, CountryId ruler, IReadOnlyList<int> provinces, bool isReleased, CountryId? overlord = null)
    {
        var (id, isColony) = (state.World.Countries[country].Id, state.World.IsColony(country));
        if (isColony)
        {
            state.World.Found(country, state.Now);
        }

        Independence.Restore(state, country, ruler, ruler, provinces);
        PoliticsRulebook.Found(state, country, overlord is { } model ? state.World.IndexOf(model) : null);
        state.Memories.Add(new Memory(
            id, ruler, isReleased ? MemoryKind.Favoured : isColony ? MemoryKind.Offended : MemoryKind.Conquered, state.Now));
        state.Report(isColony ? new CountryFounded(state.Now, id, ruler, isReleased) : isReleased
            ? new CountryLiberated(state.Now, id, ruler)
            : new CountryRestored(state.Now, id, ruler));
        if (overlord is { } other)
        {
            Begin(state, id, other, AutonomyAfterRelease);
        }
    }

    private static CommandResult CheckRelease(GameState state, ReleaseCountry command)
    {
        if (!state.World.Exists(command.Country) || state.IsAlive(command.Country))
        {
            return CommandResult.InvalidCountry;
        }

        var country = state.World.IndexOf(command.Country);
        return !FindProvinces(state, country, command.Issuer).Contains(state.World.IndexOf(state.World.Countries[country].CapitalProvince))
                ? CommandResult.NotYourProvince
            : command.AsSubject && state.Relations.FindDependency(command.Issuer) is not null ? CommandResult.Dependent
            : command.AsSubject && state.Unrest[country] > MostUnrest ? CommandResult.TooRestive
            : CommandResult.Accepted;
    }

    private static void Release(GameState state, ReleaseCountry command)
    {
        var country = state.World.IndexOf(command.Country);
        Free(
            state, country, command.Issuer, FindProvinces(state, country, command.Issuer), isReleased: true,
            command.AsSubject ? command.Issuer : null);
    }
}
