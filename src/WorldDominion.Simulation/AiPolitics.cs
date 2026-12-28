using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Leads the domestic politics of the computer's countries, only through commands.</summary>
internal sealed class AiPolitics(GameState state, Func<GameCommand, CommandResult> execute)
{
    /// <summary>Below the first satisfaction a government begins to do something, above the second one it stops.</summary>
    private const int Alarming = 380;
    private const int Content = 520;

    /// <summary>Before an election a government cares for its image.</summary>
    private const int CampaignDays = 240;

    /// <summary>It spends money only if the treasury holds the income of so many days.</summary>
    private const int NeedyDays = 15;

    /// <summary>Chance per month in 1000 that an authoritarian government allows elections, if so many stand behind democrats who do not rule.</summary>
    private const int FreedomChance = 3;
    private const int DemocraticSupport = 500;

    /// <summary>Radicals need so many days after an election to get rid of the parliament.</summary>
    private const int TakeoverDays = 45;

    /// <param name="country">The country.</param>
    /// <param name="index">Its number.</param>
    public void Act(CountryId country, int index)
    {
        if (state.Catalog.Politics is not { } rules || state.Politics[index] is not { } politics)
        {
            return;
        }

        LeadForm(rules, country, politics);
        var policy = Choose(index, politics);
        if (policy != politics.Policy)
        {
            execute(new SetDomesticPolicy(country, policy));
        }
    }

    /// <summary>Radicals abolish the elections that brought them to power. Others give in to a people of democrats some day.</summary>
    private void LeadForm(PoliticsRules rules, CountryId country, CountryPolitics politics)
    {
        var ruling = rules.Parties[politics.Ruling];
        if (politics.Form == GovernmentForm.Democracy)
        {
            if (ruling.IsRadical && politics.NextElection is { } next
                && next > PoliticsRulebook.After(state.Now, TakeoverDays)
                && next <= PoliticsRulebook.After(state.Now, (politics.ElectionMonths * 30) - TakeoverDays)
                && PoliticsRulebook.CheckForm(state, country, ruling.Form) == CommandResult.Accepted)
            {
                execute(new ChangeGovernmentForm(country, ruling.Form));
            }

            return;
        }

        var democrats = rules.Parties.Where((party, i) => party.Form == GovernmentForm.Democracy && i != politics.Ruling)
            .Sum(party => politics.Support[PoliticsRulebook.IndexOf(rules, party.Id)]);
        // Movements that never wanted elections give in only when the people are dissatisfied.
        var isWilling = ruling.Form == GovernmentForm.Democracy || politics.Satisfaction < Alarming;
        if (politics.Form != GovernmentForm.Dictatorship && isWilling && democrats >= DemocraticSupport && state.Events.Draw(1000) < FreedomChance)
        {
            execute(new ChangeGovernmentForm(country, GovernmentForm.Democracy));
        }
    }

    private DomesticPolicy Choose(int index, CountryPolitics politics)
    {
        var economy = state.Economies[index];
        if (politics.Form != GovernmentForm.Democracy && politics.Satisfaction < PoliticsRulebook.GetLimit(state.Catalog.Politics!, politics.Form))
        {
            return DomesticPolicy.Repression;
        }

        if (economy.Money < EconomySystem.GetIncome(state.Industry[index].Output, economy.Mode) * NeedyDays)
        {
            return DomesticPolicy.None;
        }

        var isActive = politics.Policy == DomesticPolicy.Reforms;
        return politics.Satisfaction < (isActive ? Content : Alarming) ? DomesticPolicy.Reforms
            : politics.Form == GovernmentForm.Democracy && politics.NextElection <= PoliticsRulebook.After(state.Now, CampaignDays)
                ? DomesticPolicy.Propaganda
            : DomesticPolicy.None;
    }
}
