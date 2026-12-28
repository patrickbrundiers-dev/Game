using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Ends treaties, proposals and peace conferences whose time has run out, once a day.</summary>
internal sealed class DiplomacySystem(GameState state) : ISimulationSystem
{
    private const int HoursPerDay = 24;

    public void Tick(GameTime time)
    {
        if (time.HoursSinceStart % HoursPerDay != 0)
        {
            return;
        }

        PeaceRules.Expire(state);
        foreach (var offer in state.Relations.Offers.Where(offer => offer.Expires <= time).ToArray())
        {
            state.Relations.Remove(offer);
        }

        foreach (var treaty in state.Relations.Treaties.Where(treaty => treaty.Until <= time).ToArray())
        {
            // Nobody leaves an ally in the middle of a common war.
            if (treaty.Kind == TreatyKind.Alliance && state.EnemiesOf(treaty.First).Intersect(state.EnemiesOf(treaty.Second)).Any())
            {
                continue;
            }

            DiplomacyRules.End(state, treaty.Kind, treaty.First, treaty.Second);
            state.Report(new TreatyExpired(state.Now, treaty));
        }
    }
}
