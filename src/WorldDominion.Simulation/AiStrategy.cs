using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Gives the computer's countries aims of their own under the <see cref="WorldOrder"/>: they arm against their opponents,
/// find allies against them and attack them when they are strong enough. Like <see cref="AiSystem"/> it acts only through commands.
/// </summary>
internal sealed class AiStrategy(GameState state, WorldOrder? order, CountryId player, Func<GameCommand, CommandResult> execute)
{
    private const int HoursPerDay = 24;

    /// <summary>A country thinks about allies once in this many days, and three times as seldom about war.</summary>
    private const int PlanDays = 30;
    private const int WarPlanDays = 90;

    /// <summary>The player is asked for an alliance only once in this many days.</summary>
    private const int PlayerOfferDays = 720;

    /// <summary>Whoever is disliked this much is an opponent.</summary>
    private const int HostilePoints = -40;

    /// <summary>Nobody remains the ally of a country it would dislike this much without the alliance.</summary>
    private const int EstrangedPoints = -20;
    private const int AlliancePoints = 40;

    private const int MostAllies = 4;
    private const int AllianceDays = 10 * 365;

    /// <summary>After a war a country begins no other one for so many years. Some countries wait longer than others,
    /// so that the same coalitions do not fight at regular intervals.</summary>
    private const int RestYears = 8;
    private const int RestVariety = 6;

    /// <summary>Nobody fights the same enemy again for so many years, unless it is about the homeland.</summary>
    private const int SameEnemyYears = 20;

    /// <summary>Advantage in percent that a country wants which neither likes nor dislikes the other one.
    /// Every point of dislike lowers it by one, and every second point of aggression as well.</summary>
    private const int CautiousAdvantage = 175;
    private const int LeastAdvantage = 110;

    /// <summary>Allies count this much if they have the same opponent, but are not at war with it yet.</summary>
    private const int LikelyAllyPercent = 75;

    /// <summary>With fewer transports, nobody begins a war across the sea.</summary>
    private const int LeastTransports = 3;

    private RelationBoard? _board;
    private long[]? _powers;

    public bool IsActive => order is not null && state.Now >= order.From;

    /// <summary>What countries think of each other in this hour. Games are saved between the hours, so a loaded one sees the same.</summary>
    private RelationBoard Board => _board ??= new RelationBoard(state, order);

    /// <summary>Must be called at the beginning of every hour.</summary>
    public void Begin() => (_board, _powers) = (null, null);

    /// <summary>Whether a country should arm because an opponent is as strong as itself or stronger.</summary>
    public bool WantsArms(CountryId country)
    {
        if (!IsActive)
        {
            return false;
        }

        var board = Board;
        var powers = _powers ??= [.. state.World.Countries.Select(other => state.PowerOf(other.Id))];
        var own = state.World.IndexOf(country);
        for (var other = 0; other < powers.Length; other++)
        {
            if (other != own && powers[other] * 5 / 4 >= powers[own] && board.GetPoints(own, other) <= HostilePoints)
            {
                return true;
            }
        }

        return false;
    }

    public void Act(CountryDefinition country, GameTime time, int index, CountryId[] borders)
    {
        var day = (time.HoursSinceStart / HoursPerDay) + index;
        if (!IsActive || day % PlanDays != 0)
        {
            return;
        }

        var board = Board;
        LeaveFalseFriends(country.Id, board);
        FindAlly(country.Id, board, day % PlayerOfferDays == 0);
        if (day % WarPlanDays == 0 && state.PowerOf(country.Id) > 0)
        {
            ConsiderWar(country, board, borders);
        }
    }

    /// <summary>Whether two countries would gain from an alliance, seen from the first one.</summary>
    public bool WantsAlliance(CountryId country, CountryId partner) => IsActive && WantsAlliance(Board, country, partner);

    /// <summary>Whether a country has had enough of war for the time being.</summary>
    public bool IsTired(CountryId country) => IsActive && state.Memories.IsTiredOfWar(country, state.Now, RestYearsOf(country));

    /// <summary>Whether the last war between two countries is so recent that the first one does not attack the other one again.</summary>
    public bool HasFoughtRecently(CountryId country, CountryId target) => IsActive && state.Memories.HaveFought(
        state.World.IndexOf(country),
        state.World.IndexOf(target),
        state.Now,
        Board.HoldsHomeland(target, country) ? RestYearsOf(country) : SameEnemyYears);

    private int RestYearsOf(CountryId country) => RestYears + (state.World.IndexOf(country) % RestVariety);

    private bool WantsAlliance(RelationBoard board, CountryId country, CountryId partner) =>
        board.GetPoints(country, partner) >= 0
        && state.AlliesOf(country).Count() < MostAllies
        && !state.AlliesOf(country).Any(ally => state.IsAtWar(ally, partner) || IsOpponent(board, ally, partner))
        && state.World.Countries.Any(other => other.Id != country && other.Id != partner && board.IsAlive(other.Id)
            && IsOpponent(board, country, other.Id) && IsOpponent(board, partner, other.Id));

    private static bool IsOpponent(RelationBoard board, CountryId country, CountryId other) => board.GetPoints(country, other) <= HostilePoints;

    private void LeaveFalseFriends(CountryId country, RelationBoard board)
    {
        foreach (var ally in state.AlliesOf(country).ToArray())
        {
            if (board.GetPoints(country, ally) - AlliancePoints <= EstrangedPoints)
            {
                execute(new CancelTreaty(country, ally, TreatyKind.Alliance));
            }
        }
    }

    /// <summary>Proposes an alliance to the country it likes best, the stronger one if in doubt. Alliances end by themselves after some years.</summary>
    private void FindAlly(CountryId country, RelationBoard board, bool maySuggestToPlayer)
    {
        var partner = state.World.Countries.Select(other => other.Id)
            .Where(other => other != country && board.IsAlive(other) && !state.IsAtWar(country, other) && !state.IsAllied(country, other)
                && WantsAlliance(board, country, other) && (other == player ? maySuggestToPlayer : WantsAlliance(board, other, country)))
            .OrderByDescending(other => board.GetPoints(country, other)).ThenByDescending(state.PowerOf).ThenBy(other => other)
            .Select(other => (CountryId?)other).FirstOrDefault();
        if (partner is { } chosen)
        {
            var until = new GameTime(Math.Min(state.Now.HoursSinceStart + (AllianceDays * HoursPerDay), GameTime.End.HoursSinceStart));
            execute(new MakeOffer(country, chosen, OfferKind.Alliance, until));
        }
    }

    /// <summary>Attacks the most hated opponent it can reach and beat. Whoever is tired of war or has a mild government only joins the war of an ally.</summary>
    private void ConsiderWar(CountryDefinition country, RelationBoard board, CountryId[] borders)
    {
        var enemies = state.EnemiesOf(country.Id).ToArray();
        var isTired = IsTired(country.Id) || enemies.Length > 0 || PoliticsRulebook.IsMuchMilder(state, country);
        CountryId[] allies = [.. state.AlliesOf(country.Id)];
        foreach (var target in state.World.Countries.Select(other => other.Id)
            .Where(other => other != country.Id && board.IsAlive(other) && DiplomacyRules.CheckWar(state, country.Id, other) == CommandResult.Accepted
                && IsOpponent(board, country.Id, other))
            .OrderBy(other => board.GetPoints(country.Id, other)).ThenBy(other => other))
        {
            if (HasFoughtRecently(country.Id, target))
            {
                continue;
            }

            var isJoining = allies.Any(ally => state.IsAtWar(ally, target));
            if ((isTired && !isJoining) || !CanReach(country.Id, target, borders))
            {
                continue;
            }

            var wanted = isJoining
                ? LeastAdvantage
                : Math.Max(LeastAdvantage, CautiousAdvantage + board.GetPoints(country.Id, target) - (PoliticsRulebook.GetAggression(state, country) / 2));
            var side = state.PowerOf(country.Id) + allies.Sum(ally => state.IsAtWar(ally, target) ? state.PowerOf(ally)
                : IsOpponent(board, ally, target) ? state.PowerOf(ally) * LikelyAllyPercent / 100 : 0);
            var helpers = DiplomacyRules.HelpersOf(state, target, country.Id).Sum(state.PowerOf);
            if (side * 100 >= (state.PowerOf(target) + helpers) * wanted && !NuclearRules.IsDeterred(state, country.Id, target))
            {
                execute(new DeclareWar(country.Id, target));
                return;
            }
        }
    }

    private bool CanReach(CountryId country, CountryId target, CountryId[] borders) => borders.Contains(target)
        || (state.TransportsOf(country) >= LeastTransports && Fronts.CanLand(state, country, target));
}
