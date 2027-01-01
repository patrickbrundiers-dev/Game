using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Decides for the computer's countries what they ask their allies for and which wishes they fulfil.
/// Like <see cref="AiSystem"/> it acts only through commands.
/// </summary>
internal sealed class AiWishes(
    GameState state, WorldOrder? order, EconomySystem economy, SurrenderSystem surrender, AiNavy navy, Func<GameCommand, CommandResult> execute)
{
    private const int HoursPerDay = 24;

    /// <summary>A country thinks about asking for arms once in this many days.</summary>
    private const int PlanDays = 30;

    /// <summary>With losses of this share a country needs all its arms itself, and from the second one on it even breaks its promise.</summary>
    private const int PressedPercent = 10;
    private const int DesperatePercent = 30;

    /// <summary>Nobody gets arms from a country whose factories yield less than this share of its own.</summary>
    private const int LeastOutputPercent = 50;
    private const int LeastIndustry = 5;

    /// <summary>A country can use arms worth up to this share of its own output. More would only pile up there.</summary>
    private const int MostUsefulPercent = 200;

    /// <summary>More divisions than this share of the output can feed are not raised for anybody, in peace and in war.</summary>
    private const int PeaceUpkeepPercent = 60;
    private const int WarUpkeepPercent = 85;

    /// <summary>Called once a day for every country of the computer that exists.</summary>
    public void Act(CountryId country, int index)
    {
        if (!state.AlliesOf(country).Any())
        {
            return;
        }

        foreach (var wish in state.Wishes.All.Where(wish => wish.To == country && wish.State == WishState.Pending).ToArray())
        {
            var refusal = Judge(wish);
            var isGranted = refusal is null
                && execute(new AnswerWish(country, wish.From, wish.Kind, true)) == CommandResult.Accepted;
            if (!isGranted)
            {
                execute(new AnswerWish(country, wish.From, wish.Kind, false, refusal ?? WishRefusal.OwnNeed));
            }
        }

        if (state.Wishes.FindLanding(country) is { } landing)
        {
            navy.JoinLanding(country, landing);
        }

        if (((state.Now.HoursSinceStart / HoursPerDay) + index) % PlanDays == 0 && state.EnemiesOf(country).Any())
        {
            BreakPromises(country);
            AskForArms(country);
        }
    }

    /// <summary>Why a country would decline a wish, or null if it would agree.</summary>
    private WishRefusal? Judge(AllyWish wish) => new RelationBoard(state, order).GetPoints(wish.To, wish.From) < 0 ? WishRefusal.Distrust : wish.Kind switch
    {
        WishKind.Arms => JudgeArms(wish.To, wish.From, wish.Percent),
        WishKind.Landing => navy.JudgeLanding(wish.To, wish.From, state.World.IndexOf(wish.Province!.Value)),
        WishKind.Fortification => IsBorder(wish.To, state.World.IndexOf(wish.Province!.Value)) ? null : WishRefusal.NoUse,
        WishKind.Factory => state.EnemiesOf(wish.To).Any() || IsInCrisis(wish.To) ? WishRefusal.OwnNeed : null,
        _ => CanFeedMore(wish.To) ? null : WishRefusal.OwnNeed,
    };

    private WishRefusal? JudgeArms(CountryId country, CountryId recipient, int percent)
    {
        var (industry, output, _) = economy.GetBudget(country);
        var ownOutput = economy.GetBudget(recipient).Output;
        if (output * percent > ownOutput * MostUsefulPercent)
        {
            return WishRefusal.NoUse;
        }

        if (IsInCrisis(country) || industry < LeastIndustry || output * 100 < ownOutput * LeastOutputPercent
            || surrender.GetPercent(country) >= PressedPercent)
        {
            return WishRefusal.OwnNeed;
        }

        // Whoever faces a superior enemy at its own border needs every gun.
        var neighbours = state.FindNeighbours(country, _ => true);
        return neighbours.Where(other => state.IsAtWar(country, other)).Sum(state.PowerOf) > state.PowerOf(country) ? WishRefusal.OwnNeed : null;
    }

    private bool IsInCrisis(CountryId country) =>
        state.Economies[state.World.IndexOf(country)] is var own && (own.Finances.Crisis > 0 || own.Money <= 0);

    /// <summary>Fortifications are of use where somebody else than an ally could come from.</summary>
    private bool IsBorder(CountryId country, int province) =>
        state.Graph.GetNeighbours(province).Any(link => !state.IsFriendly(country, link.Province));

    private bool CanFeedMore(CountryId country)
    {
        var (_, output, upkeep) = economy.GetBudget(country);
        return !IsInCrisis(country) && upkeep * 100 < output * (state.EnemiesOf(country).Any() ? WarUpkeepPercent : PeaceUpkeepPercent);
    }

    /// <summary>A country that is about to fall keeps its arms for itself.</summary>
    private void BreakPromises(CountryId country)
    {
        if (surrender.GetPercent(country) < DesperatePercent)
        {
            return;
        }

        foreach (var wish in state.Wishes.All.Where(wish => wish is { Kind: WishKind.Arms, State: WishState.Granted } && wish.To == country).ToArray())
        {
            if (state.Relations.FindSupport(country, wish.From) is { } support)
            {
                execute(new SetSupport(country, wish.From, support.MoneyPercent, 0));
            }
        }
    }

    /// <summary>A country that fights superior enemies asks the strongest ally that could help, one after the other.</summary>
    private void AskForArms(CountryId country)
    {
        if (state.EnemiesOf(country).Sum(state.PowerOf) <= state.PowerOf(country))
        {
            return;
        }

        var ally = state.AlliesOf(country)
            .Where(other => WishRules.Check(state, Ask(other), order) == CommandResult.Accepted && JudgeArms(other, country, AllyWish.UsualPercent) is null)
            .OrderByDescending(other => economy.GetBudget(other).Output).ThenBy(other => other)
            .Select(other => (CountryId?)other).FirstOrDefault();
        if (ally is { } chosen)
        {
            execute(Ask(chosen));
        }

        MakeWish Ask(CountryId other) => new(country, other, WishKind.Arms, Percent: AllyWish.UsualPercent);
    }
}
