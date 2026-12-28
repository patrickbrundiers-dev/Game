using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Lets dependent countries gain autonomy, month by month, until they are free.</summary>
internal sealed class DependencySystem(GameState state, WorldOrder? order) : ISimulationSystem
{
    private const int HoursPerDay = 24;
    private const int Days = 30;

    /// <summary>Points per month, and more of them once the time of the empires is over.</summary>
    private const int Growth = 1;
    private const int ModernGrowth = 2;
    private const int ModernGrowthUnderDictators = 1;

    /// <summary>More points if the other country has an economic crisis or fights a war.</summary>
    private const int WeaknessGrowth = 1;

    /// <summary>Troops of the other country in the dependent one take these points away.</summary>
    private const int Calming = 2;

    public void Tick(GameTime time)
    {
        if (time.HoursSinceStart == 0 || time.HoursSinceStart % (Days * HoursPerDay) != 0)
        {
            return;
        }

        foreach (var dependency in state.Relations.Dependencies.ToArray())
        {
            var autonomy = Math.Clamp(dependency.Autonomy + GetGrowth(dependency, time), 0, Dependency.Full);
            if (autonomy == Dependency.Full)
            {
                DependencyRules.End(state, dependency, DependencyEnd.Grown);
            }
            else
            {
                state.Relations.Set(dependency with { Autonomy = autonomy });
            }
        }
    }

    private int GetGrowth(Dependency dependency, GameTime time)
    {
        var overlord = state.World.IndexOf(dependency.Overlord);
        var isModern = order is not null && time >= order.From;
        var isHarsh = state.Politics[overlord]?.Form is GovernmentForm.Dictatorship or GovernmentForm.Authoritarian;
        var isWeak = state.Economies[overlord].Finances.Crisis > 0 || state.EnemiesOf(dependency.Overlord).Any();
        var hasTroops = state.TroopsOf(dependency.Overlord).Any(division =>
            !state.Graph.IsSea(division.Location) && state.World.GetController(division.Location) == dependency.Subject);
        return Growth
            + (!isModern ? 0 : isHarsh ? ModernGrowthUnderDictators : ModernGrowth)
            + (isWeak ? WeaknessGrowth : 0)
            - (hasTroops ? Calming : 0);
    }
}
