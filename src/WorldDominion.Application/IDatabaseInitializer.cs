namespace WorldDominion.Application;

/// <summary>Creates the game database or brings an existing one up to the current schema.</summary>
public interface IDatabaseInitializer
{
    /// <summary>Applies all missing migrations. Calling it again changes nothing.</summary>
    /// <returns>The schema version after initialization.</returns>
    int Initialize(CancellationToken cancellationToken = default);
}
