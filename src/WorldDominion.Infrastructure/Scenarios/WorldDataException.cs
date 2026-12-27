namespace WorldDominion.Infrastructure.Scenarios;

/// <summary>A scenario file is damaged or contradicts itself.</summary>
public sealed class WorldDataException(string message, Exception? innerException = null)
    : Exception(message, innerException);
