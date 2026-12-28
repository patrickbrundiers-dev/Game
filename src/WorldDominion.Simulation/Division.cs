using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>A division in the running simulation. Places are numbered as in <see cref="ProvinceGraph"/>.</summary>
internal sealed class Division(DivisionId id, string name, string shortName, UnitTypeDefinition type, CountryId owner, int location, CountryResearch research,
    CountryId? origin = null)
{
    public DivisionId Id { get; } = id;

    public string Name { get; private set; } = name;

    public string ShortName { get; private set; } = shortName;

    public UnitTypeDefinition Type { get; private set; } = type;

    public CountryId Owner { get; } = owner;

    /// <summary>The country that sent it if it consists of volunteers. They fight with the technologies of that country.</summary>
    public CountryId? Origin { get; private set; } = origin;

    /// <summary>The volunteers have no country any more to which they could return. They belong to their new one from now on.</summary>
    public void Settle() => Origin = null;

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

    /// <summary>What a wing of aircraft does. Everything else rests.</summary>
    public AirMission Mission { get; set; } = type.UsualMission;

    /// <summary>Fighting power when attacking with the technologies of its country, in hundredths.</summary>
    public int Attack => Type.Attack * research.GetPercent(ResearchEffectKind.Attack, Type.Class);

    /// <summary>Fighting power when defending with the technologies of its country, in hundredths.</summary>
    public int Defense => Type.Defense * research.GetPercent(ResearchEffectKind.Defense, Type.Class);

    /// <summary>How well it withstands enemy power, in percent of a division of 1933.</summary>
    public int Protection => Type.Protection * research.GetPercent(ResearchEffectKind.Defense, Type.Class) / 100;

    /// <summary>How fast it finds its order again, in percent of a division without any tactics.</summary>
    public int Recovery => research.GetPercent(ResearchEffectKind.Recovery);

    /// <summary>What its country knows.</summary>
    public CountryResearch Research => research;

    /// <summary>Marching distance per day with the technologies of its country.</summary>
    public int KilometresPerDay => Type.KilometresPerDay * research.GetPercent(ResearchEffectKind.Speed, Type.Class) / 100;

    /// <summary>Fighting power of the whole army is compared with this value. Condition counts, supply does not.</summary>
    public long Power => (long)(Attack + Defense) * Strength / DivisionCondition.Full / 100;

    /// <summary>Hours this division needs for a distance.</summary>
    public int HoursFor(int kilometres) =>
        Math.Max(1, ((kilometres * 24) + KilometresPerDay - 1) / KilometresPerDay);

    /// <summary>Gives the division the equipment of another type. Its name follows if it contains the old type.</summary>
    public void Equip(UnitTypeDefinition type)
    {
        Name = Rename(Name, Type.DivisionName, type.DivisionName);
        ShortName = Rename(ShortName, Type.DivisionShortName, type.DivisionShortName);
        Type = type;
    }

    private static string Rename(string name, string from, string to) =>
        name.EndsWith(from, StringComparison.Ordinal) ? name[..^from.Length] + to : name;
}
