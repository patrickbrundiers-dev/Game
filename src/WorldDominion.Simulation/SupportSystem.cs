using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Ends support when its reason is gone, and lets the tension with the other side grow as long as something is sent.</summary>
internal sealed class SupportSystem(GameState state) : ISimulationSystem
{
    private const int HoursPerDay = 24;
    private const int Days = 30;

    public void Tick(GameTime time)
    {
        if (state.Relations.Supports.Count == 0)
        {
            return;
        }

        var isMonth = time.HoursSinceStart > 0 && time.HoursSinceStart % (Days * HoursPerDay) == 0;
        foreach (var support in state.Relations.Supports.ToArray())
        {
            if (!SupportRules.IsNeeded(state, support))
            {
                SupportRules.End(state, support);
            }
            else if (isMonth)
            {
                Continue(support);
            }
        }
    }

    private void Continue(ForeignSupport support)
    {
        var change = SupportRules.GetTension(state, support);
        var tension = Math.Clamp(support.Tension + change, 0, ForeignSupport.Full);
        if (change == 0)
        {
            return;
        }

        if (tension == 0 && change < 0)
        {
            // Nothing has been sent for a long time, and nobody holds it against the supporter any more.
            state.Relations.Remove(support);
            return;
        }

        state.Relations.Set(support with { Tension = tension });
        var against = SupportRules.FindOpponents(state, support.Recipient);
        if (change > 0)
        {
            // A movement remembers it once it has a country.
            if (state.EnemiesOf(support.Recipient).Any())
            {
                state.Memories.Add(new Memory(support.Recipient, support.Supporter, MemoryKind.Favoured, state.Now));
            }

            if (tension >= ForeignSupport.Known)
            {
                foreach (var opponent in against)
                {
                    state.Memories.Add(new Memory(opponent, support.Supporter, MemoryKind.Meddled, state.Now));
                }
            }
        }

        if (against.Length == 0)
        {
            return;
        }

        var strongest = against.MaxBy(state.PowerOf);
        if (support.Tension < ForeignSupport.Known && tension >= ForeignSupport.Known)
        {
            state.Report(new SupportRevealed(state.Now, support.Supporter, support.Recipient, strongest));
        }

        if (tension == ForeignSupport.Full)
        {
            foreach (var opponent in against)
            {
                state.Relations.Remove(TreatyKind.NonAggression, opponent, support.Supporter);
                state.Relations.Remove(TreatyKind.Guarantee, opponent, support.Supporter);
            }

            if (support.Tension < ForeignSupport.Full)
            {
                state.Report(new SupportEscalated(state.Now, support.Supporter, support.Recipient, strongest));
            }
        }
    }
}
