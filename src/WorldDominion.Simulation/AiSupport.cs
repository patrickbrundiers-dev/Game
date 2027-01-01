using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Decides for the computer's great powers whom they help in the wars of others. They help whoever fights against a country that they
/// dislike, and movements in the lands of their opponents. Like <see cref="AiSystem"/> it acts only through commands.
/// </summary>
internal sealed class AiSupport(GameState state, WorldOrder? order, Func<GameCommand, CommandResult> execute)
{
    /// <summary>Whoever is disliked this much is worth some money. For help to a movement it takes an opponent.</summary>
    private const int DislikedPoints = -20;
    private const int HostilePoints = -40;

    /// <summary>Nobody helps a country that it dislikes more than this itself.</summary>
    private const int LeastPoints = -10;

    /// <summary>How much better a country must like one side than the other one to help, and to help with all its might.</summary>
    private const int Preference = 35;
    private const int StrongPreference = 60;

    private const int SmallPercent = 5;
    private const int LargePercent = 10;

    /// <summary>Volunteers go only from an army of this size, and they come home when they have lost so much of their strength.</summary>
    private const int LeastArmy = 16;
    private const int MostVolunteers = 2;
    private const int WornOutPercent = 40;

    /// <summary>With so much tension it becomes too dangerous to provoke a stronger country, and below this it begins again.</summary>
    private const int Dangerous = 700;
    private const int Harmless = 300;

    /// <summary>Nothing is given away as long as the treasury does not hold the income of so many days.</summary>
    private const int NeedyDays = 30;

    /// <summary>Advantage in percent over the supporter and all present enemies that a country wants before it takes revenge.</summary>
    private const int RevengeAdvantage = 150;

    /// <summary>Called once a month for every country of the computer that exists.</summary>
    public void Act(CountryId country, int index)
    {
        TakeRevenge(country);
        ForeignSupport[] current = [.. state.Relations.Supports.Where(support =>
            support.Supporter == country && !state.Wishes.HasPromisedArms(country, support.Recipient))];
        var chosen = CanHelp(country, index) ? Choose(country) : null;
        foreach (var support in current)
        {
            if (support.Recipient != chosen?.Recipient && support.IsActive)
            {
                execute(new SetSupport(country, support.Recipient, 0, 0));
            }

            var volunteers = SupportRules.VolunteersOf(state, country, support.Recipient).ToArray();
            if (volunteers.Length > 0 && (support.Recipient != chosen?.Recipient
                || volunteers.Sum(division => division.Strength) * 100L < (long)volunteers.Length * DivisionCondition.Full * WornOutPercent))
            {
                execute(new RecallVolunteers(country, support.Recipient));
            }
        }

        if (chosen is { } help && !state.Wishes.HasPromisedArms(country, help.Recipient))
        {
            Help(country, help.Recipient, help.Preference);
        }
    }

    private bool CanHelp(CountryId country, int index)
    {
        var economy = state.Economies[index];
        return state.GreatPowers(order).Contains(index)
            && !state.EnemiesOf(country).Any()
            && economy.Finances.Crisis == 0
            && economy.Money >= EconomySystem.GetIncome(state.Industry[index].Output, economy.Mode) * NeedyDays;
    }

    /// <summary>The side in a war or the movement that a country would like to help most.</summary>
    private (CountryId Recipient, int Preference)? Choose(CountryId country)
    {
        (CountryId Recipient, int Preference)? best = null;
        var bestValue = 0L;
        RelationBoard? board = null;
        for (var other = 0; other < state.World.Countries.Count; other++)
        {
            var id = state.World.Countries[other].Id;
            var isAtWar = state.EnemiesOf(id).Any();
            if ((!isAtWar && (state.Unrest[other] == 0 || order is null || state.Now < order.From))
                || SupportRules.Check(state, new SetSupport(country, id, 1, 0), order) != CommandResult.Accepted)
            {
                continue;
            }

            board ??= new RelationBoard(state, order);
            var opponents = SupportRules.FindOpponents(state, id);
            var dislike = opponents.Min(opponent => board.GetPoints(country, opponent));
            var liking = isAtWar ? board.GetPoints(country, id) : 0;
            var preference = liking - dislike;
            if (dislike > (isAtWar ? DislikedPoints : HostilePoints) || liking < LeastPoints || preference < Preference
                || IsTooDangerous(country, id, opponents))
            {
                continue;
            }

            // Help is worth most where the enemy is not far superior.
            var value = preference + (isAtWar ? Math.Min(100, state.PowerOf(id) * 100 / Math.Max(1, opponents.Sum(state.PowerOf))) : 0);
            if (value > bestValue)
            {
                (best, bestValue) = ((id, preference), value);
            }
        }

        return best;
    }

    /// <summary>Whether a stronger country could lose its patience. Whoever has stopped because of that waits until it has calmed down.</summary>
    private bool IsTooDangerous(CountryId country, CountryId recipient, CountryId[] opponents) =>
        state.Relations.FindSupport(country, recipient) is { } support
        && support.Tension >= (support.IsActive ? Dangerous : Harmless)
        && opponents.Any(opponent => state.PowerOf(opponent) > state.PowerOf(country));

    private void Help(CountryId country, CountryId recipient, int preference)
    {
        var percent = preference >= StrongPreference ? LargePercent : SmallPercent;
        if (state.Relations.FindSupport(country, recipient) is not { } support || (support.MoneyPercent, support.ArmsPercent) != (percent, percent))
        {
            execute(new SetSupport(country, recipient, percent, percent));
        }

        if (preference < StrongPreference || !state.EnemiesOf(recipient).Any() || state.TroopsOf(country).Count() < LeastArmy)
        {
            return;
        }

        var missing = MostVolunteers - SupportRules.VolunteersOf(state, country, recipient).Count();
        foreach (var division in state.TroopsOf(country)
            .Where(division => division.Strength == DivisionCondition.Full && division.Path.Count == 0 && !division.IsFighting && division.Origin is null)
            .Reverse().Take(missing).ToArray())
        {
            execute(new SendVolunteers(country, division.Id, recipient));
        }
    }

    /// <summary>Attacks a country that has supported its enemies for too long, if it is weak enough.</summary>
    private void TakeRevenge(CountryId country)
    {
        foreach (var support in state.Relations.Supports.Where(support => support.Tension == ForeignSupport.Full && support.IsActive).ToArray())
        {
            if (!SupportRules.FindOpponents(state, support.Recipient).Contains(country)
                || DiplomacyRules.CheckWar(state, country, support.Supporter) != CommandResult.Accepted)
            {
                continue;
            }

            var others = state.EnemiesOf(country).Sum(state.PowerOf)
                + DiplomacyRules.HelpersOf(state, support.Supporter, country).Sum(state.PowerOf);
            if (state.PowerOf(country) * 100 >= (state.PowerOf(support.Supporter) + others) * RevengeAdvantage
                && !NuclearRules.IsDeterred(state, country, support.Supporter)
                && Fronts.CanReach(state, country, support.Supporter))
            {
                execute(new DeclareWar(country, support.Supporter));
                return;
            }
        }
    }
}
