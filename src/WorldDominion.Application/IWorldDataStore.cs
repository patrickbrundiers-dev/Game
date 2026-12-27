using WorldDominion.Contracts;

namespace WorldDominion.Application;

/// <summary>Holds the static data of the current scenario.</summary>
public interface IWorldDataStore
{
    /// <summary>
    /// Replaces the stored scenario if the file differs from the one imported last. Either everything is replaced or nothing.
    /// </summary>
    /// <returns>Whether an import was necessary.</returns>
    bool ImportIfChanged(Stream scenario, CancellationToken cancellationToken = default);

    /// <summary>Loads the stored scenario.</summary>
    /// <exception cref="InvalidOperationException">No scenario has been imported yet.</exception>
    WorldData Load();
}
