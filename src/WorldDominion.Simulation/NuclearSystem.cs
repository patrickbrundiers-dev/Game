using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Lets the consequences of nuclear strikes work on and fade: shock, contamination, and soot that brings hunger to the whole world.</summary>
internal sealed class NuclearSystem(GameState state) : ISimulationSystem
{
    private const int HoursPerDay = 24;
    private const int Days = 30;

    /// <summary>The shock fades by a point in so many days.</summary>
    private const int ShockDays = 10;

    /// <summary>Contamination and soot lose this share every month, so after about three years a third is left.</summary>
    private const int FadingShare = 36;

    /// <summary>In a completely contaminated province, one in so many inhabitants dies or leaves for good every month.</summary>
    private const int FalloutVictims = 100;

    /// <summary>In the deepest winter, hunger kills one in so many people of the whole world every month. Half of the winter kills a quarter of that.</summary>
    private const int HungerVictims = 25;

    public void Tick(GameTime time)
    {
        if (time.HoursSinceStart % HoursPerDay != 0)
        {
            return;
        }

        var day = time.HoursSinceStart / HoursPerDay;
        for (var country = 0; country < state.Nuclear.Forces.Length; country++)
        {
            if (!state.Nuclear.HasForce(country))
            {
                continue;
            }

            ref var force = ref state.Nuclear.Forces[country];
            if (force.Shock > 0 && day % ShockDays == 0)
            {
                force = force with { Shock = force.Shock - 1 };
            }

            if (!state.IsAlive(force.Country))
            {
                state.Nuclear.Forget(country);
            }
            else if (force.Percent + force.Warheads > 0 && PeaceRules.IsDisarmed(state, force.Country))
            {
                force = force with { Percent = 0, HasPlants = false, Work = 0, Warheads = 0 };
            }
        }

        if (day % Days == 0)
        {
            Fade();
        }
    }

    private void Fade()
    {
        var book = state.Nuclear;
        long winter = book.Winter;
        for (var province = 0; province < book.Fallout.Length; province++)
        {
            var fallout = book.Fallout[province];
            if (fallout == 0 && winter == 0)
            {
                continue;
            }

            var people = state.World.GetPopulation(province);
            var dead = (people / FalloutVictims * fallout / ProvinceFallout.Full) + (people / HungerVictims * winter / Catalog.Unit * winter / Catalog.Unit);
            state.World.SetPopulation(province, people - dead);
            book.Fallout[province] = fallout - Fading(fallout);
        }

        if (book.Soot > 0)
        {
            book.Soot -= Fading(book.Soot);
            state.Industry.Forget();
        }

        static int Fading(int value) => (value + FadingShare - 1) / FadingShare;
    }
}
