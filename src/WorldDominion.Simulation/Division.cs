using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>A division in the running simulation. Places are numbered as in <see cref="ProvinceGraph"/>.</summary>
internal sealed class Division(DivisionId id, string name, string shortName, UnitTypeDefinition type, CountryId owner, int location)
{
    public DivisionId Id { get; } = id;

    public string Name { get; } = name;

    public string ShortName { get; } = shortName;

    public UnitTypeDefinition Type { get; } = type;

    public CountryId Owner { get; } = owner;

    /// <summary>The province or sea zone it is in.</summary>
    public int Location { get; set; } = location;

    /// <summary>The places still to reach, the target last.</summary>
    public Queue<int> Path { get; set; } = [];

    /// <summary>Hours left until the next place of the path is reached.</summary>
    public int StageHoursLeft { get; set; }

    public int Strength { get; set; } = DivisionCondition.Full;

    public int Organisation { get; set; } = DivisionCondition.Full;

    /// <summary>A retreating division marches to the end of its path and takes no orders.</summary>
    public bool IsRetreating { get; set; }

    /// <summary>Found anew by <see cref="CombatSystem"/> in every tick, so it is not saved.</summary>
    public bool IsFighting { get; set; }

    public ArmyGroupId? ArmyGroup { get; set; }

    /// <summary>Fighting power of the whole army is compared with this value. Condition counts, supply does not.</summary>
    public long Power => (long)(Type.Attack + Type.Defense) * Strength / DivisionCondition.Full;

    /// <summary>Hours this division needs for a distance.</summary>
    public int HoursFor(int kilometres) =>
        Math.Max(1, ((kilometres * 24) + Type.KilometresPerDay - 1) / Type.KilometresPerDay);
}
