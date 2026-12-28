using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Decides for the computer's countries about treaties and peace. Like <see cref="AiSystem"/> it acts only through commands.
/// </summary>
internal sealed class AiDiplomacy(
    GameState state, SurrenderSystem surrender, AiStrategy strategy, IReadOnlyList<TreatyDefinition> plan, CountryId player, Func<GameCommand, CommandResult> execute)
{
    private const int HoursPerDay = 24;

    /// <summary>A country thinks about peace once in this many days.</summary>
    private const int PeacePlanDays = 30;

    /// <summary>Nobody accepts peace on equal terms before this many days of war if there is fighting.</summary>
    private const int LeastWarDays = 90;

    /// <summary>After this many days without a decision, a country wants peace.</summary>
    private const int StalemateDays = 730;

    /// <summary>After this many days, enemies that cannot reach each other make peace.</summary>
    private const int UnreachableDays = 180;

    /// <summary>From this loss on, a much weaker country gives up provinces for peace. See <see cref="SurrenderSystem.GetPercent"/>.</summary>
    private const int DesperatePercent = 50;

    /// <summary>Under the <see cref="WorldOrder"/> wars are about provinces, not about the end of a country.
    /// From this loss on, the loser gives up what it has lost, and the winner is content with it.</summary>
    private const int LimitedPercent = 25;
    private const int LimitedDays = 120;
    private const int LimitedStalemateDays = 365;

    /// <summary>A difference of losses up to this is a draw.</summary>
    private const int DrawPercent = 10;

    /// <summary>A country at least this aggressive is a threat to its neighbours.</summary>
    private const int ThreateningAggression = 40;

    public void Act(CountryId country, GameTime time, int index)
    {
        foreach (var offer in state.Relations.Offers.Where(offer => offer.To == country).ToArray())
        {
            execute(new AnswerOffer(country, offer.From, offer.Kind, Accepts(offer)));
        }

        FollowPlan(country, time);
        if (((time.HoursSinceStart / HoursPerDay) + index) % PeacePlanDays == 0)
        {
            SeekPeace(country);
        }
    }

    /// <summary>Proposes the treaties of the scenario that begin today.</summary>
    private void FollowPlan(CountryId country, GameTime time)
    {
        foreach (var treaty in plan)
        {
            if (time < treaty.From || time.HoursSinceStart >= treaty.From.HoursSinceStart + HoursPerDay)
            {
                continue;
            }

            // In mutual treaties one side proposes and the other accepts. The player is always asked.
            var isMutual = treaty.Kind != TreatyKind.Guarantee;
            var (proposer, partner) = isMutual && treaty.First == player
                ? (treaty.Second, treaty.First)
                : (treaty.First, treaty.Second);
            if (proposer == country)
            {
                execute(treaty.Kind switch
                {
                    TreatyKind.Alliance => new MakeOffer(country, partner, OfferKind.Alliance, treaty.Until),
                    TreatyKind.NonAggression => new MakeOffer(country, partner, OfferKind.NonAggression, treaty.Until),
                    _ => new GiveGuarantee(country, partner),
                });
            }
        }
    }

    private bool Accepts(DiplomaticOffer offer) => offer.Kind switch
    {
        OfferKind.Alliance => IsPlanned(offer, TreatyKind.Alliance) || HaveCommonThreat(offer.To, offer.From)
            || strategy.WantsAlliance(offer.To, offer.From),
        OfferKind.NonAggression => IsPlanned(offer, TreatyKind.NonAggression)
            || PoliticsRulebook.GetAggression(state, state.World.GetCountry(offer.To)) == 0
            || state.PowerOf(offer.To) < state.PowerOf(offer.From),
        _ => AcceptsPeace(offer),
    };

    private bool IsPlanned(DiplomaticOffer offer, TreatyKind kind) => plan.Any(treaty =>
        treaty.Kind == kind
        && Diplomacy.Pair(treaty.First, treaty.Second) == Diplomacy.Pair(offer.From, offer.To)
        && treaty.From <= state.Now
        && !(treaty.Until <= state.Now));

    /// <summary>Whether the same dangerous country is an enemy or a stronger neighbour of both.</summary>
    private bool HaveCommonThreat(CountryId country, CountryId partner)
    {
        // Nobody binds itself to an enemy of its allies.
        if (state.AlliesOf(country).Any(ally => state.IsAtWar(ally, partner)))
        {
            return false;
        }

        return ThreatsOf(country).Except([partner]).Intersect(ThreatsOf(partner).Except([country])).Any();
    }

    /// <summary>Aggressive neighbours that are not allies.</summary>
    public IEnumerable<CountryId> ThreatsOf(CountryId country) => state.FindNeighbours(country, _ => true)
        .Where(other => PoliticsRulebook.GetAggression(state, state.World.GetCountry(other)) >= ThreateningAggression && !state.IsAllied(country, other))
        .Union(state.EnemiesOf(country));

    private bool AcceptsPeace(DiplomaticOffer offer)
    {
        var (own, enemy) = (surrender.GetPercent(offer.To), surrender.GetPercent(offer.From));
        var days = DaysOfWar(offer.To, offer.From);
        if (own >= DesperatePercent && IsMuchWeaker(offer.To, offer.From))
        {
            return true;
        }

        if (!Fronts.CanReach(state, offer.To, offer.From) && !Fronts.CanReach(state, offer.From, offer.To))
        {
            return true;
        }

        // Whoever has what it wanted stops, if the enemy pays for it.
        if (strategy.IsActive && offer.Kind == OfferKind.ConquestPeace && enemy - own >= LimitedPercent && days >= LimitedDays)
        {
            return true;
        }

        // Whoever is winning goes on, and whoever is losing buys time only without giving up provinces.
        var isWinning = enemy - own > DrawPercent;
        return offer.Kind == OfferKind.StatusQuoPeace
            ? !isWinning && days >= LeastWarDays
            : own <= enemy && days >= (isWinning ? LongWarDays : LeastWarDays);
    }

    private void SeekPeace(CountryId country)
    {
        foreach (var enemy in state.EnemiesOf(country).ToArray())
        {
            var (own, other) = (surrender.GetPercent(country), surrender.GetPercent(enemy));
            var days = DaysOfWar(country, enemy);
            if (own >= DesperatePercent && IsMuchWeaker(country, enemy))
            {
                execute(new MakeOffer(country, enemy, OfferKind.ConquestPeace));
            }
            else if (days >= UnreachableDays && !Fronts.CanReach(state, country, enemy) && !Fronts.CanReach(state, enemy, country))
            {
                execute(new MakeOffer(country, enemy, own <= other ? OfferKind.ConquestPeace : OfferKind.StatusQuoPeace));
            }
            else if (strategy.IsActive && days >= LimitedDays && own - other >= LimitedPercent)
            {
                execute(new MakeOffer(country, enemy, OfferKind.ConquestPeace));
            }
            else if (days >= LongWarDays && Math.Abs(own - other) <= DrawPercent)
            {
                execute(new MakeOffer(country, enemy, own < other ? OfferKind.ConquestPeace : OfferKind.StatusQuoPeace));
            }
        }
    }

    private int LongWarDays => strategy.IsActive ? LimitedStalemateDays : StalemateDays;

    private bool IsMuchWeaker(CountryId country, CountryId enemy) => state.PowerOf(country) * 2 < state.PowerOf(enemy);

    private long DaysOfWar(CountryId a, CountryId b) => state.Relations.WarSince(a, b) is { } since
        ? (state.Now.HoursSinceStart - since.HoursSinceStart) / HoursPerDay
        : 0;
}
