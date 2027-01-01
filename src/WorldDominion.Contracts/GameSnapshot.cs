namespace WorldDominion.Contracts;

/// <summary>Everything that changes during a game. Together with the scenario it describes the game completely.</summary>
/// <param name="ScenarioId">The scenario this game is based on.</param>
/// <param name="Time">Current game time.</param>
/// <param name="Player">The country of the player.</param>
/// <param name="Owners">The owner of every province, sorted by province.</param>
/// <param name="Divisions">All divisions, sorted by number.</param>
/// <param name="NextDivision">The number of the next division to be created.</param>
/// <param name="Wars">All wars, sorted.</param>
/// <param name="ArmyGroups">All army groups, sorted by number.</param>
/// <param name="NextArmyGroup">The number of the next army group to be created.</param>
/// <param name="Economies">The economy of every country, sorted by country. Those left out begin as at the start of the scenario.</param>
/// <param name="Treaties">All treaties in force, sorted.</param>
/// <param name="Offers">All proposals without an answer, sorted.</param>
/// <param name="Factories">Provinces whose number of factories has changed since the start, sorted by province.</param>
/// <param name="Research">The research of every country, sorted by country. Those left out know what is usual at this time.</param>
/// <param name="Memories">What the countries remember about each other, sorted.</param>
/// <param name="Unrest">How restive conquered countries are, sorted by country. Those left out are calm.</param>
/// <param name="Damage">Provinces whose factories are damaged, sorted by province.</param>
/// <param name="Populations">The inhabitants of every province, sorted by province, or nothing if they are as many as usual at this time.</param>
/// <param name="Fortifications">Provinces whose fortifications have changed since the start, sorted by province.</param>
/// <param name="Conferences">Conquered countries about which their conquerors still have to decide, sorted by loser and victor.</param>
/// <param name="Duties">What defeated countries owe, sorted by country and victor.</param>
/// <param name="Events">Everything about events, or null if the game is older than they are.</param>
/// <param name="LacksFleets">Whether the game is older than the fleets, so that those of the scenario have to be added.</param>
/// <param name="LacksAirForces">The same for aircraft and everything about them in the technology tree.</param>
/// <param name="Politics">Domestic politics of every country, sorted by country, or null if the game is older than they are.</param>
/// <param name="Founded">Countries that came into being during the game, sorted by country.</param>
/// <param name="Dependencies">Countries that depend on others, sorted by country, or null if the game is older than they are.</param>
/// <param name="Supports">Who helps whom in a war or a movement, sorted by supporter and recipient.</param>
/// <param name="Nuclear">Nuclear weapons and what they left behind, or null if there are none.</param>
/// <param name="Wishes">What allies have asked each other for, sorted by the two countries and the kind.</param>
public sealed record GameSnapshot(
    string ScenarioId,
    GameTime Time,
    CountryId Player,
    IReadOnlyList<ProvinceOwner> Owners,
    IReadOnlyList<DivisionSnapshot> Divisions,
    DivisionId NextDivision,
    IReadOnlyList<War> Wars,
    IReadOnlyList<ArmyGroupSnapshot> ArmyGroups,
    ArmyGroupId NextArmyGroup,
    IReadOnlyList<EconomySnapshot> Economies,
    IReadOnlyList<Treaty> Treaties,
    IReadOnlyList<DiplomaticOffer> Offers,
    IReadOnlyList<ProvinceFactories> Factories,
    IReadOnlyList<ResearchSnapshot> Research,
    IReadOnlyList<Memory> Memories,
    IReadOnlyList<Unrest> Unrest,
    IReadOnlyList<ProvinceDamage> Damage,
    IReadOnlyList<ProvincePopulation> Populations,
    IReadOnlyList<ProvinceFortification> Fortifications,
    IReadOnlyList<PeaceConference> Conferences,
    IReadOnlyList<PeaceDuty> Duties,
    EventSnapshot? Events = null,
    bool LacksFleets = false,
    bool LacksAirForces = false,
    IReadOnlyList<Politics>? Politics = null,
    IReadOnlyList<FoundedCountry>? Founded = null,
    IReadOnlyList<Dependency>? Dependencies = null,
    IReadOnlyList<ForeignSupport>? Supports = null,
    NuclearSnapshot? Nuclear = null,
    IReadOnlyList<AllyWish>? Wishes = null);

/// <summary>The number of factories in a province now.</summary>
public readonly record struct ProvinceFactories(ProvinceId Province, int Count);

/// <summary>The inhabitants of a province now, in thousandths of a person, so that small provinces grow as well.</summary>
public readonly record struct ProvincePopulation(ProvinceId Province, long Count);

/// <summary>The level of the fortifications in a province now.</summary>
public readonly record struct ProvinceFortification(ProvinceId Province, int Level);

/// <summary>How much of the factories in a province stands still after attacks from the air.</summary>
/// <param name="Province">The province.</param>
/// <param name="Permille">The part that stands still, in thousandths.</param>
public readonly record struct ProvinceDamage(ProvinceId Province, int Permille);

/// <summary>Who owns a province now, and whose troops hold it.</summary>
/// <param name="Province">The province.</param>
/// <param name="Country">Its owner under law. It changes when a country gives up, in a peace and through transfers of the scenario.</param>
/// <param name="Controller">Who holds it. During a war this can be an enemy of the owner.</param>
public readonly record struct ProvinceOwner(ProvinceId Province, CountryId Country, CountryId Controller)
{
    /// <summary>A province that its owner holds.</summary>
    public ProvinceOwner(ProvinceId province, CountryId country)
        : this(province, country, country)
    {
    }
}

/// <summary>Two countries at war. <paramref name="First"/> is always the smaller ID.</summary>
/// <param name="First">One side.</param>
/// <param name="Second">The other side.</param>
/// <param name="Since">When it began.</param>
public readonly record struct War(CountryId First, CountryId Second, GameTime Since);

/// <summary>An army group in the middle of a game.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Owner">The country it belongs to.</param>
/// <param name="Number">Number within its country.</param>
/// <param name="Order">What it does.</param>
/// <param name="Target">The country its order is directed against.</param>
public sealed record ArmyGroupSnapshot(
    ArmyGroupId Id, CountryId Owner, int Number, ArmyGroupOrder Order, CountryId? Target);

/// <summary>The economy of a country in the middle of a game. Money and goods are counted in thousandths.</summary>
/// <param name="Country">The country.</param>
/// <param name="FormedDivisions">How many divisions it has raised since the start. It gives the next one its name.</param>
/// <param name="Mode">How much of the industry works for the state.</param>
/// <param name="ModeSince">When the mode was last changed, or null if never.</param>
/// <param name="ConstructionPercent">Share of construction when divisions are waiting as well.</param>
/// <param name="Money">What the treasury holds.</param>
/// <param name="Fallen">Soldiers lost since the start.</param>
/// <param name="LacksFuel">Whether the daily needs of its divisions were not met on the last day.</param>
/// <param name="Queue">Divisions in production, the current one first.</param>
/// <param name="Construction">Factories and fortifications being built, the current one first.</param>
/// <param name="ModernisationPercent">Share of the work that goes into new equipment for old divisions.</param>
/// <param name="ModernisationWork">What is done for the next division, in the steps of its new type.</param>
/// <param name="Goods">Its goods. Those left out are neither in store nor needed.</param>
/// <param name="Spending">Its voluntary expenses.</param>
/// <param name="Mourned">Soldiers who have fallen since the inhabitants were last counted.</param>
/// <param name="Finances">Its debts and its crisis.</param>
public sealed record EconomySnapshot(
    CountryId Country,
    int FormedDivisions,
    EconomyMode Mode,
    GameTime? ModeSince,
    int ConstructionPercent,
    long Money,
    long Fallen,
    bool LacksFuel,
    int ModernisationPercent,
    long ModernisationWork,
    IReadOnlyList<ProductionItem> Queue,
    IReadOnlyList<ConstructionItem> Construction,
    IReadOnlyList<GoodSnapshot> Goods,
    Spending Spending = default,
    long Mourned = 0,
    Finances Finances = default);

/// <summary>What a country spends on its people and on science.</summary>
/// <param name="Social">Percent of the income for the people.</param>
/// <param name="Science">Percent of the income for science.</param>
/// <param name="SocialLevel">What has come of it, in thousandths of a percent.</param>
/// <param name="ScienceLevel">The same for science.</param>
public readonly record struct Spending(int Social, int Science, int SocialLevel, int ScienceLevel);

/// <summary>What a country has of a good. See <see cref="GoodInfo"/>.</summary>
public readonly record struct GoodSnapshot(GoodId Good, long Stock, long Usage, bool MayImport = true, bool MayExport = true);

/// <summary>A factory or a level of fortifications being built.</summary>
/// <param name="Province">Where it will stand.</param>
/// <param name="Progress">Thousandths of a factory day already spent on it, without the work in its material.</param>
/// <param name="IsFortification">Whether it is a level of fortifications instead of a factory.</param>
public readonly record struct ConstructionItem(ProvinceId Province, long Progress, bool IsFortification = false);

/// <summary>A division in production.</summary>
/// <param name="Type">Its unit type.</param>
/// <param name="Progress">Thousandths of a factory day already spent on it, without the work in its equipment.</param>
public readonly record struct ProductionItem(UnitTypeId Type, long Progress);

/// <summary>A division in the middle of a game.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Name">Display name.</param>
/// <param name="ShortName">Name for the map.</param>
/// <param name="Type">Its unit type.</param>
/// <param name="Owner">The country it belongs to.</param>
/// <param name="Location">The province or sea zone it is in.</param>
/// <param name="Path">The provinces and sea zones still to reach, the target last.</param>
/// <param name="StageHoursLeft">Hours left in the current stage, 0 while it stands.</param>
/// <param name="Strength">See <see cref="DivisionInfo"/>.</param>
/// <param name="Organisation">See <see cref="DivisionInfo"/>.</param>
/// <param name="IsRetreating">Whether it is retreating.</param>
/// <param name="ArmyGroup">The army group that leads it, if any.</param>
/// <param name="Mission">What it does if it is a wing of aircraft.</param>
/// <param name="Origin">The country that sent it if it consists of volunteers.</param>
public sealed record DivisionSnapshot(
    DivisionId Id,
    string Name,
    string ShortName,
    UnitTypeId Type,
    CountryId Owner,
    PlaceId Location,
    IReadOnlyList<PlaceId> Path,
    int StageHoursLeft,
    int Strength = DivisionCondition.Full,
    int Organisation = DivisionCondition.Full,
    bool IsRetreating = false,
    ArmyGroupId? ArmyGroup = null,
    AirMission Mission = AirMission.Rest,
    CountryId? Origin = null);
