using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Decides for the computer about colonies and dependent countries. Like <see cref="AiSystem"/> it acts only through commands.
/// Democracies let others go in time. Dictators hold on to everything until it frees itself.
/// </summary>
internal sealed class AiEmpires(GameState state, SurrenderSystem surrender, WorldOrder? order, Func<GameCommand, CommandResult> execute)
{
    /// <summary>With so much autonomy a democracy lets a dependent country go.</summary>
    private const int ReleaseAutonomy = 800;

    /// <summary>A dependent country breaks free if its army has this share of the other one's power, or if the other one is about to give up.</summary>
    private const int DaringPercent = 60;
    private const int DefeatPercent = 50;

    /// <summary>Called once a month for every country of the computer that exists.</summary>
    public void Act(CountryId country, int index)
    {
        if (state.Relations.FindDependency(country) is { Autonomy: >= Dependency.Breakable } own
            && state.PowerOf(country) > 0
            && (state.PowerOf(country) * 100 >= state.PowerOf(own.Overlord) * DaringPercent || surrender.GetPercent(own.Overlord) >= DefeatPercent))
        {
            execute(new BreakFree(country));
        }

        if (order is null || state.Now < order.From
            || state.Politics[index]?.Form is GovernmentForm.Dictatorship or GovernmentForm.Authoritarian)
        {
            return;
        }

        foreach (var dependency in state.Relations.Dependencies
            .Where(dependency => dependency.Overlord == country && dependency.Autonomy >= ReleaseAutonomy).ToArray())
        {
            execute(new ReleaseSubject(country, dependency.Subject));
        }

        for (var colony = 0; colony < state.Unrest.Length; colony++)
        {
            if (state.Unrest[colony] >= UnrestSystem.YieldPoints && state.World.IsColony(colony)
                && state.World.GetOwner(state.World.IndexOf(state.World.Countries[colony].CapitalProvince)) == country)
            {
                execute(new ReleaseCountry(country, state.World.Countries[colony].Id, false));
            }
        }
    }
}
