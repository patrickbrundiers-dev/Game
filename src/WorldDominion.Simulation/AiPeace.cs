using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Decides for the computer about conquered countries. Whoever wanted the land keeps it, except for the homeland of allies.
/// All others give everything back to those who live there, and let the loser pay and disarm.
/// </summary>
internal sealed class AiPeace(GameState state, IReadOnlyList<WarGoal> goals, CountryId player, Func<GameCommand, CommandResult> execute)
{
    private const int ReparationPercent = 20;

    public void Act()
    {
        if (state.Conferences.Count == 0)
        {
            return;
        }

        // Whoever holds the capital decides whether the loser lives on, so the others wait for that.
        foreach (var conference in state.Conferences.Values
            .Where(conference => conference.Victor != player)
            .OrderByDescending(conference => conference.Provinces.Contains(state.World.GetCountry(conference.Loser).CapitalProvince))
            .ThenBy(conference => conference.Loser).ThenBy(conference => conference.Victor).ToArray())
        {
            Decide(conference);
        }
    }

    private void Decide(PeaceConference conference)
    {
        var (loser, victor) = (conference.Loser, conference.Victor);
        var wantsLand = state.World.GetCountry(victor).Ai.Aggression > 0
            || goals.Any(goal => goal.Country == victor && goal.Target == loser);
        var awards = new List<ProvinceAward>();
        foreach (var id in conference.Provinces)
        {
            var province = state.World.IndexOf(id);
            var home = state.World.Countries[state.World.GetHomeIndex(province)];
            if (home.Id != victor
                && !state.IsAtWar(home.Id, victor)
                && (wantsLand
                    ? state.IsAllied(home.Id, victor) && state.IsAlive(home.Id)
                    : state.IsAlive(home.Id) || conference.Provinces.Contains(home.CapitalProvince))
                && state.World.GetOwner(province) == victor && state.World.GetController(province) == victor)
            {
                awards.Add(new ProvinceAward(id, home.Id));
            }
        }

        execute(new SettlePeace(victor, loser, awards, wantsLand ? 0 : ReparationPercent, !wantsLand));
    }
}
