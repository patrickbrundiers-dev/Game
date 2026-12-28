using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Lets events happen once a day, and takes the most likely decision where there was none in time.</summary>
internal sealed class EventSystem(GameState state, WorldOrder? order) : ISimulationSystem
{
    private const int HoursPerDay = 24;
    private const int ChanceScale = 10_000;
    private const int ForgettingDays = 30;

    public void Tick(GameTime time)
    {
        if (time.HoursSinceStart % HoursPerDay != 0)
        {
            return;
        }

        var book = state.Events;
        EventRulebook.EndImprovements(state);
        if (time.HoursSinceStart % (ForgettingDays * HoursPerDay) == 0)
        {
            NewsDesk.Forget(state);
        }

        foreach (var open in book.Open.Values.ToArray())
        {
            if (!state.IsAlive(open.Country) || (open.Partner is { } partner && !state.IsAlive(partner)))
            {
                book.Open.Remove((open.Country, open.Event));
            }
            else if (open.Ends <= state.Now)
            {
                EventRulebook.Decide(state, new DecideEvent(open.Country, open.Event, EventRulebook.GetDefault(state, open)), order);
            }
        }

        foreach (var planned in book.Planned.Where(planned => planned.Due <= state.Now).ToArray())
        {
            book.Planned.Remove(planned);
            if (state.IsAlive(planned.Country))
            {
                EventRulebook.TryOccur(state, book.Get(planned.Event), planned.Country, planned.Partner, order);
            }
        }

        foreach (var definition in book.Dated)
        {
            // Nearly all of them lie in the past or in the future, so that is asked first.
            if (definition.From <= time && !(definition.Until <= time)
                && definition.Country is { } country && !book.Past.ContainsKey((definition.Id, country)) && state.IsAlive(country))
            {
                EventRulebook.TryOccur(state, definition, country, null, order);
            }
        }

        if (book.ByChance.Count > 0)
        {
            for (var country = 0; country < state.World.Countries.Count; country++)
            {
                if (book.Draw(ChanceScale) < book.Rules.DailyChance && state.Industry[country].Provinces > 0)
                {
                    PickByChance(state.World.Countries[country].Id);
                }
            }
        }
    }

    private void PickByChance(CountryId country)
    {
        var possible = state.IsAlive(country)
            ? state.Events.ByChance.Where(definition => EventRulebook.CanOccur(state, definition, country, order)).ToList()
            : [];
        while (possible.Count > 0)
        {
            var choice = state.Events.DrawByWeight([.. possible.Select(definition => (long)definition.Weight)]);
            if (EventRulebook.TryOccur(state, possible[choice], country, null, order))
            {
                return;
            }

            // There was no other country or no province for it.
            possible.RemoveAt(choice);
        }
    }
}
