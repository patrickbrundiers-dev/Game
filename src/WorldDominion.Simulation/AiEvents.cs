using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Decides about events for the computer's countries: by chance, but with the weights that the scenario gives the choices.</summary>
internal sealed class AiEvents(GameState state, CountryId player, Func<GameCommand, CommandResult> execute)
{
    public void Act()
    {
        foreach (var open in state.Events.Open.Values.Where(open => open.Country != player).ToArray())
        {
            var choices = state.Events.Get(open.Event).Choices;
            long[] weights = [.. choices.Select((choice, i) =>
                EventRulebook.Check(state, new DecideEvent(open.Country, open.Event, i)) == CommandResult.Accepted ? choice.Weight : 0L)];
            if (weights.Sum() > 0)
            {
                execute(new DecideEvent(open.Country, open.Event, state.Events.DrawByWeight(weights)));
            }
        }
    }
}
