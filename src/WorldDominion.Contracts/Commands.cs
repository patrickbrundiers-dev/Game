namespace WorldDominion.Contracts;

/// <summary>
/// An order from a country. Players and the computer use the same commands,
/// and nothing else may change the world from outside.
/// </summary>
/// <param name="Issuer">The country that gives the order.</param>
public abstract record GameCommand(CountryId Issuer);

/// <summary>Sends a division to a province on the shortest way, by ship if there is no way over land, or warships to a sea zone.
/// Enemies in the province are attacked. The division leaves its army group.</summary>
public sealed record MoveDivision(CountryId Issuer, DivisionId Division, PlaceId Target) : GameCommand(Issuer);

/// <summary>Stops a division where it is. Troops at sea cannot stop.</summary>
public sealed record StopDivision(CountryId Issuer, DivisionId Division) : GameCommand(Issuer);

/// <summary>Gives a wing of aircraft another mission.</summary>
/// <param name="Issuer">Who gives the order.</param>
/// <param name="Division">The wing.</param>
/// <param name="Mission">What it shall do.</param>
public sealed record SetAirMission(CountryId Issuer, DivisionId Division, AirMission Mission) : GameCommand(Issuer);

/// <summary>Begins a war at once. Whoever has promised to defend the target joins it.</summary>
public sealed record DeclareWar(CountryId Issuer, CountryId Target) : GameCommand(Issuer);

/// <summary>Proposes a treaty or peace. The other country answers later.</summary>
/// <param name="Issuer">The country that gives the order.</param>
/// <param name="Target">Who shall answer.</param>
/// <param name="Kind">What is proposed.</param>
/// <param name="Until">When the treaty shall end, or null if it shall have no end. It means nothing for peace.</param>
public sealed record MakeOffer(CountryId Issuer, CountryId Target, OfferKind Kind, GameTime? Until = null) : GameCommand(Issuer);

/// <summary>Accepts or declines a proposal of another country.</summary>
public sealed record AnswerOffer(CountryId Issuer, CountryId From, OfferKind Kind, bool Accept) : GameCommand(Issuer);

/// <summary>Promises to defend another country. It needs no consent.</summary>
public sealed record GiveGuarantee(CountryId Issuer, CountryId Target) : GameCommand(Issuer);

/// <summary>
/// Ends a treaty. Pacts of non-aggression go on for a while, and allies may not attack each other during that time either.
/// </summary>
public sealed record CancelTreaty(CountryId Issuer, CountryId Partner, TreatyKind Kind) : GameCommand(Issuer);

/// <summary>Decides about the provinces of a conquered country and what it owes if it lives on.</summary>
/// <param name="Issuer">The conqueror.</param>
/// <param name="Loser">The conquered country.</param>
/// <param name="Awards">Provinces that the conqueror gives away. It keeps all others.</param>
/// <param name="ReparationPercent">Share of its taxes that the loser pays. See <see cref="PeaceTerms"/>.</param>
/// <param name="Disarm">Whether the loser may have only a small army.</param>
/// <param name="AsSubject">Whether the loser depends on the conqueror from now on. See <see cref="Dependency"/>.</param>
public sealed record SettlePeace(
    CountryId Issuer, CountryId Loser, IReadOnlyList<ProvinceAward> Awards, int ReparationPercent, bool Disarm, bool AsSubject = false) : GameCommand(Issuer);

/// <summary>Gives a colony or a conquered country its independence.</summary>
/// <param name="Issuer">Who holds its capital.</param>
/// <param name="Country">The country that does not exist now.</param>
/// <param name="AsSubject">Whether it still depends on the issuer. See <see cref="Dependency"/>.</param>
public sealed record ReleaseCountry(CountryId Issuer, CountryId Country, bool AsSubject) : GameCommand(Issuer);

/// <summary>Helps a country in its war, or a movement for independence, with money and arms.</summary>
/// <param name="Issuer">Who helps.</param>
/// <param name="Recipient">A country at war, or a colony or conquered country that does not exist now.</param>
/// <param name="MoneyPercent">Share of the taxes, up to <see cref="ForeignSupport.MostPercent"/>.</param>
/// <param name="ArmsPercent">Share of the work for the state. If both are 0, the help ends.</param>
public sealed record SetSupport(CountryId Issuer, CountryId Recipient, int MoneyPercent, int ArmsPercent) : GameCommand(Issuer);

/// <summary>Sends a division as volunteers into a war of another country, which leads it from then on.</summary>
/// <param name="Issuer">To whom the division belongs.</param>
/// <param name="Division">Troops on land or a wing of aircraft that stand in their own country.</param>
/// <param name="Recipient">A country at war.</param>
public sealed record SendVolunteers(CountryId Issuer, DivisionId Division, CountryId Recipient) : GameCommand(Issuer);

/// <summary>Calls all volunteers in a country home.</summary>
public sealed record RecallVolunteers(CountryId Issuer, CountryId Recipient) : GameCommand(Issuer);

/// <summary>Asks an ally for something. The ally answers later.</summary>
/// <param name="Issuer">Who asks.</param>
/// <param name="Target">The ally.</param>
/// <param name="Kind">What it is about.</param>
/// <param name="Province">Where to build or to land.</param>
/// <param name="Percent">Share of the ally's work that shall go into arms, up to <see cref="ForeignSupport.MostPercent"/>.</param>
public sealed record MakeWish(CountryId Issuer, CountryId Target, WishKind Kind, ProvinceId? Province = null, int Percent = 0) : GameCommand(Issuer);

/// <summary>Accepts or declines the wish of an ally.</summary>
/// <param name="Issuer">Who answers.</param>
/// <param name="From">Who has asked.</param>
/// <param name="Kind">What it is about.</param>
/// <param name="Accept">Whether the country agrees.</param>
/// <param name="Reason">Why it declines, if it says so.</param>
public sealed record AnswerWish(CountryId Issuer, CountryId From, WishKind Kind, bool Accept, WishRefusal? Reason = null) : GameCommand(Issuer);

/// <summary>Calls off a common landing. Shortly before the day the partner does not forget it.</summary>
/// <param name="Issuer">Who calls it off.</param>
/// <param name="Partner">With whom it was agreed.</param>
public sealed record CallOffLanding(CountryId Issuer, CountryId Partner) : GameCommand(Issuer);

/// <summary>Decides how much work goes into the nuclear programme.</summary>
/// <param name="Issuer">The country.</param>
/// <param name="Percent">Share of the work for the state, up to <see cref="NuclearForce.MostPercent"/>.</param>
public sealed record SetNuclearProgram(CountryId Issuer, int Percent) : GameCommand(Issuer);

/// <summary>Decides whether the country strikes back at once when nuclear weapons strike it.</summary>
public sealed record SetRetaliation(CountryId Issuer, bool Retaliates) : GameCommand(Issuer);

/// <summary>Takes warheads apart for good.</summary>
public sealed record ScrapWarheads(CountryId Issuer, int Warheads) : GameCommand(Issuer);

/// <summary>Strikes a province of an enemy with nuclear weapons. That cannot be undone, and the whole world remembers it.</summary>
/// <param name="Issuer">Who strikes.</param>
/// <param name="Target">A province that an enemy holds.</param>
/// <param name="Warheads">How many, up to <see cref="NuclearForce.MostPerStrike"/>.</param>
public sealed record LaunchNuclearStrike(CountryId Issuer, ProvinceId Target, int Warheads) : GameCommand(Issuer);

/// <summary>Lets a dependent country go.</summary>
public sealed record ReleaseSubject(CountryId Issuer, CountryId Subject) : GameCommand(Issuer);

/// <summary>A dependent country with enough autonomy declares itself free.</summary>
public sealed record BreakFree(CountryId Issuer) : GameCommand(Issuer);

/// <summary>Decides about an event.</summary>
/// <param name="Issuer">The country where it happened.</param>
/// <param name="Event">The event.</param>
/// <param name="Choice">Number of the choice, starting at 0.</param>
public sealed record DecideEvent(CountryId Issuer, WorldEventId Event, int Choice) : GameCommand(Issuer);

/// <summary>Adds a division to the end of the production queue.</summary>
public sealed record ProduceDivision(CountryId Issuer, UnitTypeId Type) : GameCommand(Issuer);

/// <summary>Removes an entry from the production queue. The work already done is lost.</summary>
/// <param name="Issuer">The country that gives the order.</param>
/// <param name="Index">Place in the queue, starting at 0.</param>
public sealed record CancelProduction(CountryId Issuer, int Index) : GameCommand(Issuer);

/// <summary>Changes how much of the industry works for the state. The next change has to wait for a while.</summary>
public sealed record SetEconomyMode(CountryId Issuer, EconomyMode Mode) : GameCommand(Issuer);

/// <summary>Adds a factory to the end of the construction queue.</summary>
public sealed record BuildFactory(CountryId Issuer, ProvinceId Province) : GameCommand(Issuer);

/// <summary>Orders another level of fortifications in a province of its own.</summary>
public sealed record BuildFortification(CountryId Issuer, ProvinceId Province) : GameCommand(Issuer);

/// <summary>Removes an entry from the construction queue. The work already done is lost.</summary>
/// <param name="Issuer">The country that gives the order.</param>
/// <param name="Index">Place in the queue, starting at 0.</param>
public sealed record CancelConstruction(CountryId Issuer, int Index) : GameCommand(Issuer);

/// <summary>Sets the share of construction, from 0 to 100, when divisions are waiting as well.</summary>
public sealed record SetConstructionShare(CountryId Issuer, int Percent) : GameCommand(Issuer);

/// <summary>Sets the share of the work, from 0 to 100, that goes into new equipment for old divisions.</summary>
public sealed record SetModernisationShare(CountryId Issuer, int Percent) : GameCommand(Issuer);

/// <summary>Sets what the state spends on its people and on science, each from 0 to 100 percent of its income.</summary>
public sealed record SetSpending(CountryId Issuer, int Social, int Science) : GameCommand(Issuer);

/// <summary>Borrows money, in thousandths.</summary>
public sealed record Borrow(CountryId Issuer, long Amount) : GameCommand(Issuer);

/// <summary>Pays back debts, in thousandths.</summary>
public sealed record RepayDebt(CountryId Issuer, long Amount) : GameCommand(Issuer);

/// <summary>Whether the country borrows by itself when the treasury runs low, and pays back when it is well filled.</summary>
public sealed record SetAutomaticLoans(CountryId Issuer, bool IsAutomatic) : GameCommand(Issuer);

/// <summary>Decides what the country does about an economic crisis.</summary>
public sealed record SetCrisisPolicy(CountryId Issuer, CrisisPolicy Policy) : GameCommand(Issuer);

/// <summary>The country pays none of its debts any more. That brings a crisis, and for years nobody lends it money.</summary>
public sealed record DeclareBankruptcy(CountryId Issuer) : GameCommand(Issuer);

/// <summary>Decides what the government does to keep its people behind it.</summary>
public sealed record SetDomesticPolicy(CountryId Issuer, DomesticPolicy Policy) : GameCommand(Issuer);

/// <summary>Brings the next election of a democracy forward.</summary>
public sealed record CallElection(CountryId Issuer) : GameCommand(Issuer);

/// <summary>Allows free elections, or lets the ruling movement abolish them.</summary>
/// <param name="Issuer">The country.</param>
/// <param name="Form">A democracy, or the form in which the ruling movement governs without elections.</param>
public sealed record ChangeGovernmentForm(CountryId Issuer, GovernmentForm Form) : GameCommand(Issuer);

/// <summary>Adds a technology to the end of the research queue, after everything it requires.</summary>
public sealed record QueueResearch(CountryId Issuer, TechnologyId Technology) : GameCommand(Issuer);

/// <summary>Removes a technology from the research queue, and those that require it. What is done already is kept.</summary>
public sealed record CancelResearch(CountryId Issuer, TechnologyId Technology) : GameCommand(Issuer);

/// <summary>Decides whether the country chooses technologies on its own when the queue is empty.</summary>
public sealed record SetAutomaticResearch(CountryId Issuer, bool IsAutomatic) : GameCommand(Issuer);

/// <summary>Decides whether a good may be bought and sold abroad.</summary>
public sealed record SetTrade(CountryId Issuer, GoodId Good, bool MayImport, bool MayExport) : GameCommand(Issuer);

/// <summary>Forms a new army group without an order. The divisions leave their old ones.</summary>
public sealed record CreateArmyGroup(CountryId Issuer, IReadOnlyList<DivisionId> Divisions) : GameCommand(Issuer);

/// <summary>Moves divisions to an army group, or out of any with null.</summary>
public sealed record AssignToArmyGroup(CountryId Issuer, ArmyGroupId? Group, IReadOnlyList<DivisionId> Divisions)
    : GameCommand(Issuer);

/// <summary>Tells an army group what to do. Every order except <see cref="ArmyGroupOrder.None"/> needs a target.</summary>
public sealed record SetArmyGroupOrder(CountryId Issuer, ArmyGroupId Group, ArmyGroupOrder Order, CountryId? Target)
    : GameCommand(Issuer);

/// <summary>What became of a command.</summary>
public enum CommandResult
{
    /// <summary>The order is being carried out.</summary>
    Accepted,

    /// <summary>There is no such division, or it belongs to another country.</summary>
    NotYourDivision,

    /// <summary>There is no such province.</summary>
    UnknownProvince,

    /// <summary>The country's troops may not enter the target.</summary>
    NoAccess,

    /// <summary>No way leads to the target.</summary>
    NoPath,

    /// <summary>All transports of the country are at sea.</summary>
    NoTransports,

    /// <summary>Troops at sea cannot stop, and warships cannot join an army group.</summary>
    AtSea,

    /// <summary>Warships need a harbour in a province that the country owns and holds.</summary>
    NoHarbour,

    /// <summary>The division is retreating and takes no orders.</summary>
    Retreating,

    /// <summary>There is no such country, or it is the country itself, or it no longer exists.</summary>
    InvalidCountry,

    /// <summary>The two countries are at war already.</summary>
    AlreadyAtWar,

    /// <summary>The two countries are not at war.</summary>
    NotAtWar,

    /// <summary>A treaty between the two countries forbids it or already contains it.</summary>
    TreatyInForce,

    /// <summary>There is no such treaty.</summary>
    NoSuchTreaty,

    /// <summary>Allies cannot be abandoned while they are at war.</summary>
    PartnerAtWar,

    /// <summary>The same proposal is waiting for an answer already.</summary>
    AlreadyOffered,

    /// <summary>There is no such proposal.</summary>
    NoSuchOffer,

    /// <summary>There is no such unit type.</summary>
    UnknownUnitType,

    /// <summary>The country lacks the technology.</summary>
    NotResearched,

    /// <summary>There is no such technology.</summary>
    UnknownTechnology,

    /// <summary>The technology was developed by other countries, and only they can research it.</summary>
    ForeignTechnology,

    /// <summary>The country knows the technology already or works on it.</summary>
    AlreadyResearched,

    /// <summary>The queue is full.</summary>
    QueueFull,

    /// <summary>The economy was changed only a short time ago.</summary>
    ChangedRecently,

    /// <summary>The province does not belong to the country, or an enemy holds it.</summary>
    NotYourProvince,

    /// <summary>The province has no room for another factory.</summary>
    NoRoom,

    /// <summary>There is no such good, or it is not traded.</summary>
    UnknownGood,

    /// <summary>The value is not allowed.</summary>
    InvalidValue,

    /// <summary>The queue has no such entry.</summary>
    NotInQueue,

    /// <summary>There is no such army group, or it belongs to another country.</summary>
    NotYourArmyGroup,

    /// <summary>The airfields of the province are full.</summary>
    NoAirfield,

    /// <summary>The country has nothing to decide about that loser.</summary>
    NoSuchConference,

    /// <summary>A conquered country lives on only if it gets its capital back.</summary>
    CapitalNeeded,

    /// <summary>The peace allows the country no more troops, not of this type, or no war of its own.</summary>
    Disarmed,

    /// <summary>A dependent country has no foreign policy of its own.</summary>
    Dependent,

    /// <summary>That country does not depend on the issuer.</summary>
    NotYourSubject,

    /// <summary>The people do not accept to depend on the issuer any longer.</summary>
    TooRestive,

    /// <summary>The country has too little autonomy to break free.</summary>
    TooLittleAutonomy,

    /// <summary>The country has nothing to decide about that event.</summary>
    NoSuchEvent,

    /// <summary>The treasury does not hold enough money.</summary>
    TooExpensive,

    /// <summary>Nobody lends the country that much.</summary>
    NoCredit,

    /// <summary>The country has no debts.</summary>
    NoDebt,

    /// <summary>The country is not in an economic crisis.</summary>
    NoCrisis,

    /// <summary>Only a democracy can do that.</summary>
    NoDemocracy,

    /// <summary>A democracy does not do that.</summary>
    NotInDemocracy,

    /// <summary>Too few people stand behind the ruling movement.</summary>
    NoSupport,

    /// <summary>Nobody holds elections during a war.</summary>
    NotInWar,

    /// <summary>The country cannot give away so much of its money or work.</summary>
    TooMuchSupport,

    /// <summary>Whoever fights a war needs all its troops itself.</summary>
    OwnWar,

    /// <summary>The country has sent as many volunteers as it can.</summary>
    TooManyVolunteers,

    /// <summary>Volunteers must stand ready on land in their own country, with at least half their strength.</summary>
    NotReady,

    /// <summary>The country supports nobody there.</summary>
    NoSuchSupport,

    /// <summary>The country does not have so many warheads.</summary>
    NotEnoughWarheads,

    /// <summary>Neither missiles nor bombers of the country reach the target.</summary>
    OutOfReach,

    /// <summary>Only an ally can be asked for that.</summary>
    NotAllied,

    /// <summary>The ally has been asked for it already, and it is too early to ask again.</summary>
    AskedRecently,

    /// <summary>There is no such wish or agreement.</summary>
    NoSuchWish,
}

/// <summary>Something that happened in the simulation.</summary>
/// <param name="Time">When it happened.</param>
public abstract record GameEvent(GameTime Time);

/// <summary>A division reached the target of its march.</summary>
public sealed record DivisionArrived(GameTime Time, DivisionId Division, PlaceId Place) : GameEvent(Time);

/// <summary>A division had to end its march early because it may no longer enter the next province.</summary>
public sealed record DivisionHalted(GameTime Time, DivisionId Division, PlaceId Place) : GameEvent(Time);

/// <summary>A division could not go on attacking.</summary>
public sealed record AttackFailed(GameTime Time, DivisionId Division, ProvinceId Province) : GameEvent(Time);

/// <summary>A division lost its battle and retreats.</summary>
public sealed record DivisionRetreated(GameTime Time, DivisionId Division, PlaceId From) : GameEvent(Time);

/// <summary>A division no longer exists.</summary>
public sealed record DivisionDestroyed(GameTime Time, string Name, CountryId Owner, PlaceId Place) : GameEvent(Time);

/// <summary>A new division is ready.</summary>
public sealed record DivisionFormed(GameTime Time, DivisionId Division, PlaceId Place) : GameEvent(Time);

/// <summary>A new factory is ready.</summary>
public sealed record FactoryBuilt(GameTime Time, ProvinceId Province, CountryId Country) : GameEvent(Time);

/// <summary>A province has better fortifications now.</summary>
public sealed record FortificationBuilt(GameTime Time, ProvinceId Province, CountryId Country, int Level) : GameEvent(Time);

/// <summary>Attacks from the air have brought another quarter of the factories in a province to a standstill.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Province">The province.</param>
/// <param name="By">Who attacked last.</param>
/// <param name="Percent">How much stands still now.</param>
public sealed record FactoriesBombed(GameTime Time, ProvinceId Province, CountryId By, int Percent) : GameEvent(Time);

/// <summary>A country knows a new technology.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Country">The country.</param>
/// <param name="Technology">The technology.</param>
/// <param name="IsFirst">Whether no other country knew it before.</param>
public sealed record TechnologyLearned(GameTime Time, CountryId Country, TechnologyId Technology, bool IsFirst) : GameEvent(Time);

/// <summary>A division got the equipment of a newer unit type.</summary>
public sealed record DivisionModernised(GameTime Time, DivisionId Division, UnitTypeId Type) : GameEvent(Time);

/// <summary>The last war of a country is over, so its industry returns to <see cref="EconomyMode.Rearmament"/>.</summary>
public sealed record WarEconomyEnded(GameTime Time, CountryId Country) : GameEvent(Time);

/// <summary>Troops took a province.</summary>
public sealed record ProvinceCaptured(GameTime Time, ProvinceId Province, CountryId By, CountryId From) : GameEvent(Time);

/// <summary>A war began.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Attacker">Who declared it.</param>
/// <param name="Defender">Who was attacked.</param>
/// <param name="AttackerPower">Fighting power of the attacker's army.</param>
/// <param name="DefenderPower">Fighting power of the defender's army.</param>
/// <param name="Reason">What spoils the relation of the two most, if anything does.</param>
public sealed record WarDeclared(
    GameTime Time, CountryId Attacker, CountryId Defender, long AttackerPower, long DefenderPower, RelationReasonKind? Reason = null) : GameEvent(Time);

/// <summary>A country gave up. Its provinces went to those who occupied them, the rest to the victor.</summary>
public sealed record CountrySurrendered(GameTime Time, CountryId Country, CountryId Victor) : GameEvent(Time);

/// <summary>A conqueror has to decide about the provinces of a country that gave up.</summary>
public sealed record ConferenceOpened(GameTime Time, CountryId Loser, CountryId Victor) : GameEvent(Time);

/// <summary>A conqueror has decided about the provinces of a country that gave up.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Loser">The country that gave up.</param>
/// <param name="Victor">The conqueror.</param>
/// <param name="IsLoserAlive">Whether the loser lives on.</param>
/// <param name="GivenAway">Number of provinces that the conqueror did not keep.</param>
/// <param name="ReparationPercent">Share of its taxes that it pays.</param>
/// <param name="IsDisarmed">Whether it may have only a small army.</param>
public sealed record PeaceSettled(
    GameTime Time, CountryId Loser, CountryId Victor, bool IsLoserAlive, int GivenAway, int ReparationPercent, bool IsDisarmed) : GameEvent(Time);

/// <summary>A country that the loser of a war had conquered is independent again.</summary>
public sealed record CountryLiberated(GameTime Time, CountryId Country, CountryId By) : GameEvent(Time);

/// <summary>What a defeated country owed is over.</summary>
public sealed record PeaceDutyEnded(GameTime Time, PeaceDuty Duty) : GameEvent(Time);

/// <summary>Something happened about which a country has to decide.</summary>
public sealed record EventOccurred(GameTime Time, OpenEvent Event) : GameEvent(Time);

/// <summary>An event is decided, or there was nothing to decide.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Event">The event.</param>
/// <param name="Choice">Number of the choice, or -1 if there was none.</param>
/// <param name="Importance">See <see cref="NewsItem"/>.</param>
public sealed record EventDecided(GameTime Time, OpenEvent Event, int Choice, int Importance) : GameEvent(Time);

/// <summary>An economic crisis begins in a country.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Country">The country.</param>
/// <param name="From">The trading partner that it came from, if it was not homemade.</param>
public sealed record CrisisBegan(GameTime Time, CountryId Country, CountryId? From) : GameEvent(Time);

/// <summary>The economic crisis of a country is over.</summary>
public sealed record CrisisEnded(GameTime Time, CountryId Country) : GameEvent(Time);

/// <summary>A country does not pay its debts any more.</summary>
public sealed record CountryBankrupt(GameTime Time, CountryId Country) : GameEvent(Time);

/// <summary>A country has elected its government.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Country">The country.</param>
/// <param name="Winner">The movement that rules from now on.</param>
/// <param name="Previous">The movement that ruled until then.</param>
/// <param name="Percent">Share of the votes for the new government's movement.</param>
public sealed record ElectionHeld(GameTime Time, CountryId Country, PartyId Winner, PartyId Previous, int Percent) : GameEvent(Time);

/// <summary>A government was overthrown.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Country">The country.</param>
/// <param name="By">The movement that rules from now on.</param>
/// <param name="Previous">The movement that ruled until then.</param>
/// <param name="Form">How the country is governed from now on.</param>
public sealed record GovernmentOverthrown(GameTime Time, CountryId Country, PartyId By, PartyId Previous, GovernmentForm Form) : GameEvent(Time);

/// <summary>A government has allowed free elections or abolished them.</summary>
public sealed record GovernmentFormChanged(GameTime Time, CountryId Country, PartyId Ruling, GovernmentForm Form) : GameEvent(Time);

/// <summary>A colony became a country.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Country">The country.</param>
/// <param name="From">Who ruled it until then.</param>
/// <param name="IsReleased">Whether it was let go. Otherwise it freed itself.</param>
public sealed record CountryFounded(GameTime Time, CountryId Country, CountryId From, bool IsReleased) : GameEvent(Time);

/// <summary>The people of a colony demand independence.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Country">The country that they want.</param>
/// <param name="Ruler">Who rules them.</param>
public sealed record IndependenceDemanded(GameTime Time, CountryId Country, CountryId Ruler) : GameEvent(Time);

/// <summary>A country depends on another one from now on.</summary>
public sealed record DependencyBegan(GameTime Time, Dependency Dependency) : GameEvent(Time);

/// <summary>A country does not depend on another one any more.</summary>
public sealed record DependencyEnded(GameTime Time, Dependency Dependency, DependencyEnd Reason) : GameEvent(Time);

/// <summary>The world has found out that a country supports one side in a war or a movement.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Supporter">Who helps.</param>
/// <param name="Recipient">Who gets the help.</param>
/// <param name="Against">Its strongest enemy or its ruler.</param>
public sealed record SupportRevealed(GameTime Time, CountryId Supporter, CountryId Recipient, CountryId Against) : GameEvent(Time);

/// <summary>The other side does not accept the support any longer. No treaty protects the supporter from it now.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Supporter">Who helps.</param>
/// <param name="Recipient">Who gets the help.</param>
/// <param name="Against">Its strongest enemy or its ruler.</param>
public sealed record SupportEscalated(GameTime Time, CountryId Supporter, CountryId Recipient, CountryId Against) : GameEvent(Time);

/// <summary>The support is over, because the war is, because one of the two gave up or because the supporter fights itself.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Support">What it was at last.</param>
/// <param name="Volunteers">Divisions that came home.</param>
public sealed record SupportEnded(GameTime Time, ForeignSupport Support, int Volunteers) : GameEvent(Time);

/// <summary>A country has asked an ally for something.</summary>
public sealed record WishMade(GameTime Time, AllyWish Wish) : GameEvent(Time);

/// <summary>An ally has answered a wish.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Wish">The wish with the answer.</param>
/// <param name="Reason">Why the ally declined, if it said so.</param>
public sealed record WishAnswered(GameTime Time, AllyWish Wish, WishRefusal? Reason) : GameEvent(Time);

/// <summary>The day of a common landing is near, so both have to send their troops soon.</summary>
public sealed record LandingNear(GameTime Time, AllyWish Wish) : GameEvent(Time);

/// <summary>An agreement or an unanswered wish has come to its end.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Wish">What it was at last.</param>
/// <param name="End">How it ended.</param>
/// <param name="By">Who broke it or called it off.</param>
public sealed record WishEnded(GameTime Time, AllyWish Wish, WishEnd End, CountryId? By = null) : GameEvent(Time);

/// <summary>A country has its first nuclear weapon.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Country">The country.</param>
/// <param name="IsFirst">Whether nobody else has any.</param>
public sealed record NuclearPowerEmerged(GameTime Time, CountryId Country, bool IsFirst) : GameEvent(Time);

/// <summary>Nuclear weapons have struck a country.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="By">Who used them.</param>
/// <param name="Against">Who was struck.</param>
/// <param name="Provinces">The provinces that were struck, sorted by ID.</param>
/// <param name="Launched">Warheads sent.</param>
/// <param name="Arrived">Warheads that got through.</param>
/// <param name="Dead">Inhabitants killed at once.</param>
/// <param name="IsRetaliation">Whether it was the answer to such a strike.</param>
public sealed record NuclearStrike(
    GameTime Time, CountryId By, CountryId Against, IReadOnlyList<ProvinceId> Provinces, int Launched, int Arrived, long Dead, bool IsRetaliation) : GameEvent(Time);

/// <summary>The soot of burning cities has darkened the sky, and harvests fail all over the world.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="By">Whose strike was the last one before.</param>
public sealed record NuclearWinterBegan(GameTime Time, CountryId By) : GameEvent(Time);

/// <summary>A conquered country is independent again.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Country">The country.</param>
/// <param name="From">Who held its capital until then.</param>
public sealed record CountryRestored(GameTime Time, CountryId Country, CountryId From) : GameEvent(Time);

/// <summary>A province changed its owner in peace, as the scenario planned it.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Province">The province.</param>
/// <param name="From">Its former owner.</param>
/// <param name="To">Its new owner.</param>
public sealed record ProvinceTransferred(GameTime Time, ProvinceId Province, CountryId From, CountryId To) : GameEvent(Time);

/// <summary>A country entered a war to defend another one.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Country">Who joined.</param>
/// <param name="Supported">Who was attacked.</param>
/// <param name="Enemy">Who attacked.</param>
public sealed record WarJoined(GameTime Time, CountryId Country, CountryId Supported, CountryId Enemy) : GameEvent(Time);

/// <summary>Two countries made peace.</summary>
public sealed record PeaceMade(GameTime Time, CountryId First, CountryId Second, OfferKind Terms) : GameEvent(Time);

/// <summary>A treaty came into force.</summary>
public sealed record TreatySigned(GameTime Time, Treaty Treaty) : GameEvent(Time);

/// <summary>A country gave notice of a treaty.</summary>
public sealed record TreatyCancelled(GameTime Time, TreatyKind Kind, CountryId By, CountryId Partner) : GameEvent(Time);

/// <summary>A treaty came to its end.</summary>
public sealed record TreatyExpired(GameTime Time, Treaty Treaty) : GameEvent(Time);

/// <summary>A country proposed something to another one.</summary>
public sealed record OfferMade(GameTime Time, DiplomaticOffer Offer) : GameEvent(Time);

/// <summary>A country declined a proposal.</summary>
public sealed record OfferDeclined(GameTime Time, DiplomaticOffer Offer) : GameEvent(Time);
