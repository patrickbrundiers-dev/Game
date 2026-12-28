using WorldDominion.Contracts;

namespace WorldDominion.Application;

/// <summary>What the player plans to do with a conquered country before they decide. It belongs to the display and is not saved.</summary>
public sealed class PeaceDraft
{
    private const int UsualPercent = 20;

    private readonly GameSession _session;
    private readonly Dictionary<ProvinceId, CountryId> _awards = [];

    /// <summary>Begins with keeping everything.</summary>
    public PeaceDraft(GameSession session, PeaceConference conference)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(conference);
        (_session, Conference) = (session, conference);
        var homes = session.GetHomelands(conference).Select(award => award.Country).ToHashSet();
        Recipients =
        [
            .. session.GetRecipients(conference)
                .OrderByDescending(country => country == conference.Loser).ThenByDescending(homes.Contains).ThenBy(country => country),
        ];
    }

    /// <summary>What it is about.</summary>
    public PeaceConference Conference { get; }

    /// <summary>Everyone who can get provinces, the loser first, then those whose homeland is among them.</summary>
    public IReadOnlyList<CountryId> Recipients { get; }

    /// <summary>Share of the loser's taxes that the player demands.</summary>
    public int ReparationPercent { get; private set; } = UsualPercent;

    /// <summary>Whether the loser may have only a small army.</summary>
    public bool Disarm { get; set; } = true;

    /// <summary>Whether the loser depends on the player from now on.</summary>
    public bool AsSubject { get; set; }

    /// <summary>The decision as a command.</summary>
    public SettlePeace Command => new(
        Conference.Victor,
        Conference.Loser,
        [.. _awards.OrderBy(entry => entry.Key).Select(entry => new ProvinceAward(entry.Key, entry.Value))],
        ReparationPercent,
        Disarm,
        AsSubject && LoserLivesOn);

    /// <summary>Whether the decision would be accepted now.</summary>
    public CommandResult Check() => _session.CheckPeace(Command);

    /// <summary>Whether the loser gets something back.</summary>
    public bool LoserLivesOn => _awards.ContainsValue(Conference.Loser) || _session.GetCountry(Conference.Loser).ProvinceCount > 0;

    /// <summary>Who gets a province. Without a decision the player keeps it.</summary>
    public CountryId GetOwner(ProvinceId province) => _awards.GetValueOrDefault(province, Conference.Victor);

    /// <summary>How many provinces a country gets.</summary>
    public int Count(CountryId country) => Conference.Provinces.Count(province => GetOwner(province) == country);

    /// <summary>Gives a province to a country, or back to the player.</summary>
    /// <returns>False if the province is not part of the conference or the country cannot get any.</returns>
    public bool Assign(ProvinceId province, CountryId country)
    {
        if (!Conference.Provinces.Contains(province))
        {
            return false;
        }

        if (country == Conference.Victor)
        {
            _awards.Remove(province);
            return true;
        }

        if (!Recipients.Contains(country))
        {
            return false;
        }

        _awards[province] = country;
        return true;
    }

    /// <summary>The player keeps everything.</summary>
    public void KeepAll() => _awards.Clear();

    /// <summary>Everything goes back to the countries to which it belonged from the start, as far as they can exist.</summary>
    public void ReturnAll()
    {
        _awards.Clear();
        foreach (var (province, country) in _session.GetHomelands(Conference))
        {
            _awards[province] = country;
        }
    }

    /// <summary>Changes the share of the taxes by some percent, within its limits.</summary>
    public void ChangeReparations(int percent) => ReparationPercent = Math.Clamp(ReparationPercent + percent, 0, PeaceTerms.MostPercent);
}
