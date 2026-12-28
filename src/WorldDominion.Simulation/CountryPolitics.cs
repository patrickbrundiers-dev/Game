using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Domestic politics of a country in the running simulation. Movements are numbered as in <see cref="PoliticsRules"/>.</summary>
internal sealed class CountryPolitics
{
    private readonly PoliticsRules _rules;
    private readonly CountryResearch _research;
    private int _ruling = -1;

    /// <summary>Creates them as they are at the start of the scenario.</summary>
    public CountryPolitics(PoliticsRules rules, PoliticsStart start, CountryResearch research)
    {
        (_rules, _research, Start) = (rules, research, start);
        Names = [.. rules.Parties.Select(party => start.Names.Where(name => name.Party == party.Id).Select(name => name.Name).FirstOrDefault() ?? party.Name)];
        Support = Complete(rules, start);

        // What people stand for in usual times. A bad start has driven some of them to the radicals.
        Tradition = [.. rules.Parties.Select((party, i) => Support[i] * 100L / PoliticsRulebook.GetMood(party, start.Satisfaction))];
        StartRuling = PoliticsRulebook.IndexOf(rules, start.Ruling);
        Reset();
    }

    public PoliticsStart Start { get; }

    public IReadOnlyList<string> Names { get; }

    /// <summary>The movement that ruled at the start.</summary>
    public int StartRuling { get; }

    /// <summary>What the movements can count on in this country before the times change it.</summary>
    public long[] Tradition { get; }

    public GovernmentForm Form { get; set; }

    /// <summary>The movement that rules. Its effects end with its rule. Whoever changes it has to call <see cref="IndustryMap.Forget"/>.</summary>
    public int Ruling
    {
        get => _ruling;
        set
        {
            Apply(_ruling, -1);
            _ruling = value;
            Apply(_ruling, 1);
        }
    }

    public GameTime? RulingSince { get; set; }

    public int Satisfaction { get; set; }

    public int Weariness { get; set; }

    public long NewFallen { get; set; }

    public DomesticPolicy Policy { get; set; }

    public GameTime? NextElection { get; set; }

    public GameTime? FormSince { get; set; }

    /// <summary>In thousandths. Together it is <see cref="Politics.Full"/>.</summary>
    public int[] Support { get; private set; }

    public int ElectionMonths => Start.ElectionMonths > 0 ? Start.ElectionMonths : _rules.ElectionMonths;

    /// <summary>Goes back to the start of the scenario.</summary>
    public void Reset()
    {
        (Form, Ruling, Satisfaction) = (Start.Form, StartRuling, Start.Satisfaction);
        (Weariness, NewFallen, Policy, NextElection, FormSince, RulingSince) = (0, 0, DomesticPolicy.None, Start.NextElection, null, null);
        Support = Complete(_rules, Start);
    }

    /// <summary>Takes over new shares in any unit, so that they add up to <see cref="Politics.Full"/>.</summary>
    public void SetSupport(IReadOnlyList<long> shares) => Support = Share(shares);

    private void Apply(int party, int sign)
    {
        if (party >= 0)
        {
            foreach (var effect in _rules.Parties[party].Effects)
            {
                _research.Adjust(effect.Kind, effect.Percent * sign);
            }
        }
    }

    /// <summary>The support at the start, with what is usual for movements that the country does not name.</summary>
    private static int[] Complete(PoliticsRules rules, PoliticsStart start)
    {
        var named = start.Support.ToDictionary(entry => entry.Party, entry => entry.Permille);
        var left = Math.Max(0, Politics.Full - named.Values.Sum());
        var usual = Math.Max(1, rules.Parties.Where(party => !named.ContainsKey(party.Id)).Sum(party => party.UsualSupport));
        return Share([.. rules.Parties.Select(party => named.TryGetValue(party.Id, out var permille) ? permille : (long)party.UsualSupport * left / usual)]);
    }

    /// <summary>What is lost by rounding goes to the strongest.</summary>
    private static int[] Share(IReadOnlyList<long> shares)
    {
        var sum = Math.Max(1, shares.Sum());
        int[] result = [.. shares.Select(share => (int)(share * Politics.Full / sum))];
        result[Array.IndexOf(result, result.Max())] += Politics.Full - result.Sum();
        return result;
    }
}
