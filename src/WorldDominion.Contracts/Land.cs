namespace WorldDominion.Contracts;

/// <summary>What the ground is like in a month.</summary>
public enum GroundCondition
{
    /// <summary>Firm ground.</summary>
    Dry,

    /// <summary>Deep mud after the thaw, before the frost or in the rainy season.</summary>
    Mud,

    /// <summary>Snow and frost.</summary>
    Snow,
}

/// <summary>A kind of land and what it does to troops.</summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="AttackPenalty">Percent of their power that attackers lose.</param>
/// <param name="VehiclePenalty">Further percent for troops that need fuel every day.</param>
/// <param name="MarchPercent">Time for a march in percent of the time on open land.</param>
public sealed record TerrainDefinition(TerrainId Id, string Name, int AttackPenalty, int VehiclePenalty, int MarchPercent);

/// <summary>What a condition of the ground does to troops.</summary>
/// <param name="Ground">The condition.</param>
/// <param name="Name">Display name.</param>
/// <param name="AttackPenalty">Percent of their power that attackers lose.</param>
/// <param name="MarchPercent">Time for a march in percent of the time on dry ground.</param>
/// <param name="RecoveryPercent">How fast troops recover, in percent of the usual speed.</param>
public sealed record WeatherDefinition(GroundCondition Ground, string Name, int AttackPenalty, int MarchPercent, int RecoveryPercent);

/// <summary>Two neighbouring provinces with a large river between them.</summary>
/// <param name="First">The province with the lower ID.</param>
/// <param name="Second">The other one.</param>
public readonly record struct RiverDefinition(ProvinceId First, ProvinceId Second);

/// <summary>How fortifications work.</summary>
/// <param name="MostLevels">The highest level.</param>
/// <param name="PenaltyPerLevel">Percent of their power that attackers lose for every level.</param>
/// <param name="Cost">Days of work for one level, without the work in the material.</param>
/// <param name="Materials">Goods that are built in.</param>
public sealed record FortificationDefinition(int MostLevels, int PenaltyPerLevel, int Cost, IReadOnlyList<GoodAmount> Materials);

/// <summary>What the land does to troops.</summary>
/// <param name="Terrains">All kinds of land, sorted by ID.</param>
/// <param name="Weathers">What mud and snow do. Without an entry a condition has no effect.</param>
/// <param name="Rivers">All borders that follow a large river, sorted.</param>
/// <param name="RiverPenalty">Percent of their power that attackers lose if they cross one.</param>
/// <param name="Fortification">How fortifications work.</param>
public sealed record LandDefinition(
    IReadOnlyList<TerrainDefinition> Terrains,
    IReadOnlyList<WeatherDefinition> Weathers,
    IReadOnlyList<RiverDefinition> Rivers,
    int RiverPenalty,
    FortificationDefinition Fortification);
