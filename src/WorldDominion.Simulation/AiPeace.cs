using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Decides for the computer about conquered countries. Whoever wanted the land keeps it, except for the homeland of allies.
/// After the great wars, and always if its government is not too aggressive, it prefers to let a loser whose land it did not claim
/// live on as a dependent country. All others give everything back to those who live there, and let the loser pay and disarm.
/// </summary>
internal sealed class AiPeace(GameState state, IReadOnlyList<WarGoal> goals, WorldOrder? order, CountryId player, Func<GameCommand, CommandResult> execute)
{
    private const int ReparationPercent = 20;

    /// <summary>Governments that are more aggressive than this annex everything as long as the great wars go on.</summary>
    private const int MostAggression = 25;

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
        var aggression = PoliticsRulebook.GetAggression(state, state.World.GetCountry(victor));
        var isLate = order is not null && state.Now >= order.From;
        var isClaimed = !isLate && goals.Any(goal => goal.Country == victor && goal.Target == loser);
        var wantsLand = aggression > 0 || isClaimed;
        if (wantsLand && !isClaimed && (isLate || aggression <= MostAggression))
        {
            // The loser keeps its homeland, but not its freedom. This fails if somebody else holds its capital.
            var home = PeaceRules.FindHomelands(state, conference).Where(award => award.Country == loser).ToArray();
            if (home.Length > 0 && execute(new SettlePeace(victor, loser, home, 0, false, AsSubject: true)) == CommandResult.Accepted)
            {
                return;
            }
        }

        ProvinceAward[] awards = [.. PeaceRules.FindHomelands(state, conference)
            .Where(award => !wantsLand || (state.IsAllied(award.Country, victor) && state.IsAlive(award.Country)))];
        execute(new SettlePeace(victor, loser, awards, wantsLand ? 0 : ReparationPercent, !wantsLand));
    }
}
