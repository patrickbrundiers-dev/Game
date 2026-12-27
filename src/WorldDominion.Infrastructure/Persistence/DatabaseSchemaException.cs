namespace WorldDominion.Infrastructure.Persistence;

/// <summary>The database file cannot be used safely with this version of the game.</summary>
public sealed class DatabaseSchemaException(string message) : Exception(message);
