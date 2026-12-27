using WorldDominion.Contracts;

namespace WorldDominion.Application;

/// <summary>Keeps saved games.</summary>
public interface ISaveGameStore
{
    /// <summary>Saves a game under a name and replaces an older one of the same name. A failure leaves the older one intact.</summary>
    /// <exception cref="ArgumentException">See <see cref="SaveGameName.IsValid"/>.</exception>
    void Save(string name, GameSnapshot snapshot, CancellationToken cancellationToken = default);

    /// <summary>Reads a saved game. The file itself is never changed, not even if it comes from an older version.</summary>
    /// <exception cref="SaveGameException">There is no such game, or it cannot be read.</exception>
    GameSnapshot Load(string name, CancellationToken cancellationToken = default);

    /// <summary>All saved games, the newest first.</summary>
    IReadOnlyList<SaveGameInfo> List();
}

/// <summary>An entry in the list of saved games.</summary>
/// <param name="Name">The name chosen by the player.</param>
/// <param name="SavedAt">When it was saved, in local time.</param>
public sealed record SaveGameInfo(string Name, DateTime SavedAt);

/// <summary>Rules for the names of saved games.</summary>
public static class SaveGameName
{
    /// <summary>Longest allowed name.</summary>
    public const int MaxLength = 40;

    /// <summary>Letters, digits, spaces, hyphens and underscores, without a space at either end.</summary>
    public static bool IsValid(string? name) =>
        name is { Length: > 0 and <= MaxLength }
        && name.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_')
        && name.Trim() == name;
}

/// <summary>A saved game cannot be used.</summary>
public class SaveGameException : Exception
{
    /// <summary>Creates the exception.</summary>
    public SaveGameException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

/// <summary>A saved game belongs to another scenario, for example to one with another start date.</summary>
public sealed class ForeignScenarioException(string scenarioId)
    : SaveGameException($"The saved game belongs to scenario {scenarioId}.")
{
    /// <summary>The scenario of the saved game.</summary>
    public string ScenarioId { get; } = scenarioId;
}
