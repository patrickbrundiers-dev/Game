using System.Globalization;
using Godot;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>German texts and small controls that several panels share.</summary>
internal static class Texts
{
    /// <summary>The game runs with invariant globalization, so the German separators are set here.</summary>
    public static readonly CultureInfo Numbers = CreateNumberFormat();

    /// <summary>Names of the months, January first.</summary>
    public static readonly string[] Months =
        ["Januar", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember"];

    /// <summary>Strength or organisation as a number from 0 to 100.</summary>
    public static int Percent(int condition) => condition * 100 / DivisionCondition.Full;

    /// <summary>Work is counted in thousandths of a factory day.</summary>
    public static string Work(long thousandths) => (thousandths / 1000.0).ToString("N1", Numbers);

    /// <summary>A number without decimals.</summary>
    public static string Whole(double number) => number.ToString("N0", Numbers);

    /// <summary>Money and stores are counted in thousandths, but nobody needs to see fractions of them.</summary>
    public static string Thousandths(long thousandths) => Whole(Math.Floor(thousandths / 1000.0));

    /// <summary>The first names of a list and how many there are besides.</summary>
    public static string Names(IEnumerable<string> names, int most = 6)
    {
        var all = names.ToArray();
        return string.Join(", ", all.Take(most)) + (all.Length > most ? $" und {all.Length - most} weitere" : string.Empty);
    }

    /// <summary>A rough number of people.</summary>
    public static string People(long people) => people >= 1_000_000
        ? $"{(people / 1_000_000.0).ToString("0.#", Numbers)} Millionen"
        : Whole(people / 1000 * 1000);

    /// <summary>Why a command was refused.</summary>
    public static string Refusal(CommandResult result) => result switch
    {
        CommandResult.NotYourDivision => "Diese Division gehört dir nicht.",
        CommandResult.NoAccess => "Dorthin dürfen diese Einheiten nicht. Fremde Provinzen öffnet nur ein Bündnis oder ein Krieg, Schiffe bleiben auf See, Flugzeuge landen nur bei dir und Verbündeten.",
        CommandResult.NoPath => "Dorthin führt kein offener Weg.",
        CommandResult.NoTransports => "Alle Transporter sind unterwegs. Mehr Fabriken an der Küste bringen mehr Transporter.",
        CommandResult.AtSea => "Das geht auf See nicht. Truppen auf See können nur ein neues Ziel bekommen, Schiffe und Flugzeuge gehören zu keiner Heeresgruppe.",
        CommandResult.NoAirfield => "Dort ist kein Flugplatz frei. Jede Provinz hat Platz für zwei Geschwader und eines mehr je Fabrik.",
        CommandResult.NoHarbour => "Schiffe kannst du nur in einer eigenen Küstenprovinz bauen.",
        CommandResult.Retreating => "Diese Division zieht sich zurück und nimmt keine Befehle an.",
        CommandResult.QueueFull => "Die Warteschlange ist voll.",
        CommandResult.NotResearched => "Dafür fehlt deinem Land die Technologie.",
        CommandResult.AlreadyResearched => "Daran arbeitet dein Land schon oder es kennt sie bereits.",
        CommandResult.ChangedRecently => "Die Wirtschaft lässt sich nur alle 90 Tage umstellen.",
        CommandResult.NotYourProvince => "Bauen kannst du nur in eigenen, nicht besetzten Provinzen.",
        CommandResult.NoRoom => "In dieser Provinz ist kein Platz für weitere Bauten.",
        CommandResult.AlreadyAtWar => "Ihr seid schon im Krieg.",
        CommandResult.TreatyInForce => "Ein Vertrag zwischen euch steht dem entgegen.",
        CommandResult.PartnerAtWar => "Ein Bündnis lässt sich im Krieg nicht kündigen.",
        CommandResult.AlreadyOffered => "Dein Angebot liegt schon vor.",
        CommandResult.NoSuchConference => "Über dieses Land ist schon entschieden.",
        CommandResult.CapitalNeeded => "Ein erobertes Land besteht nur weiter, wenn es seine Hauptstadt zurückbekommt.",
        CommandResult.Disarmed => "Der Friedensvertrag verbietet das. Dein Land darf nur wenige Divisionen zu Fuß haben und keinen Krieg beginnen.",
        CommandResult.Dependent => "Ein abhängiges Land entscheidet nicht selbst über Krieg, Frieden und Verträge.",
        CommandResult.NotYourSubject => "Dieses Land ist nicht von dir abhängig.",
        CommandResult.TooRestive => "Die Menschen dort wollen ganz unabhängig sein.",
        CommandResult.TooLittleAutonomy => "Dafür ist dein Land noch nicht selbstständig genug. Es braucht 50 %.",
        CommandResult.NoSuchOffer => "Das Angebot gilt nicht mehr.",
        CommandResult.NoSuchEvent => "Darüber ist schon entschieden.",
        CommandResult.TooExpensive => "Dafür fehlt deinem Land das Geld.",
        CommandResult.NoCredit => "So viel leiht dir niemand.",
        CommandResult.NoDebt => "Dein Land hat keine Schulden.",
        CommandResult.NoDemocracy => "Das geht nur in einer Demokratie.",
        CommandResult.NotInDemocracy => "Eine Demokratie tut das nicht.",
        CommandResult.NoSupport => "Dafür stehen zu wenige Menschen hinter der Regierung.",
        CommandResult.NotInWar => "Im Krieg wird nicht gewählt.",
        CommandResult.TooMuchSupport => $"So viel kann dein Land nicht abgeben. Alle zusammen bekommen höchstens {ForeignSupport.MostTotalPercent} %.",
        CommandResult.OwnWar => "Dein Land führt selbst Krieg und braucht alle Truppen.",
        CommandResult.TooManyVolunteers => "Mehr Freiwillige kannst du nicht schicken. Es geht ein Verband je acht Divisionen, höchstens sechs.",
        CommandResult.NotReady => "Dafür steht kein Verband bereit. Er muss in deinem Land stehen und halbwegs vollzählig sein.",
        CommandResult.NoSuchSupport => "Diese Hilfe gibt es nicht mehr.",
        CommandResult.NotAtWar => "Dort ist kein Krieg und kein Aufstand mehr.",
        CommandResult.NotEnoughWarheads => "So viele Sprengköpfe hat dein Land nicht.",
        CommandResult.OutOfReach => "Weder Raketen noch Bomber deines Landes erreichen diese Provinz.",
        CommandResult.NotAllied => "Darum kannst du nur einen Verbündeten bitten.",
        CommandResult.AskedRecently => "Darüber habt ihr gerade erst gesprochen, oder eine Landung ist schon abgemacht.",
        CommandResult.NoSuchWish => "Diese Abmachung gibt es nicht mehr.",
        CommandResult.NoCrisis => "Dein Land ist in keiner Krise.",
        _ => "Der Befehl ist nicht möglich.",
    };

    /// <summary>Why an ally cannot be asked for something now. Most refusals speak of the player's own country.</summary>
    public static string WishRefusal(CommandResult result) => result switch
    {
        CommandResult.NotResearched => "Dem Verbündeten fehlt dafür die Technologie.",
        CommandResult.Disarmed => "Ein Friedensvertrag verbietet das dem Verbündeten.",
        CommandResult.NoHarbour => "Der Verbündete hat keinen Hafen.",
        CommandResult.QueueFull => "Die Warteschlange des Verbündeten ist voll.",
        CommandResult.TooMuchSupport => "Der Verbündete gibt schon so viel ab, wie er kann.",
        CommandResult.Dependent => "Ein abhängiges Land entscheidet darüber nicht selbst.",
        _ => Refusal(result),
    };

    /// <summary>Who decides in a country.</summary>
    public static string Form(GovernmentForm form) => form switch
    {
        GovernmentForm.Democracy => "Demokratie",
        GovernmentForm.Authoritarian => "Autoritäre Herrschaft",
        GovernmentForm.Dictatorship => "Diktatur",
        _ => "Monarchie ohne Parlament",
    };

    /// <summary>Why people are satisfied or not.</summary>
    public static string Reason(SatisfactionReasonKind kind) => kind switch
    {
        SatisfactionReasonKind.Usual => "Alltag",
        SatisfactionReasonKind.Form => "Regierungsform",
        SatisfactionReasonKind.Support => "Rückhalt der Regierung",
        SatisfactionReasonKind.LongRule => "Seit Jahren keine freie Wahl",
        SatisfactionReasonKind.Social => "Ausgaben für Soziales",
        SatisfactionReasonKind.Crisis => "Wirtschaftskrise",
        SatisfactionReasonKind.Armament => "Rüstung statt Waren für alle",
        SatisfactionReasonKind.War => "Krieg",
        SatisfactionReasonKind.Fallen => "Gefallene Soldaten",
        SatisfactionReasonKind.Occupied => "Feinde im Land",
        _ => "Maßnahmen der Regierung",
    };

    /// <summary>Points of satisfaction, where ten are one percent.</summary>
    public static string Points(int points) => (points / 10.0).ToString("+0.#;−0.#;0", Numbers) + " %";

    /// <summary>Colour for satisfaction up to <see cref="Politics.Full"/>.</summary>
    public static Color SatisfactionColor(int points) => points >= 500 ? Sheet.Good : points >= 350 ? Sheet.Warning : Sheet.Bad;

    /// <summary>What a step in the info panel is called on its button.</summary>
    public static string Action(GameCommand command) => command switch
    {
        BuildFactory => "Fabrik bauen",
        BuildFortification => "Festung ausbauen",
        MakeWish { Kind: WishKind.Fortification } => "Um eine Festung hier bitten",
        MakeWish { Kind: WishKind.Factory } => "Um eine Fabrik hier bitten",
        LaunchNuclearStrike => "Atomwaffe einsetzen",
        DeclareWar => "Krieg erklären",
        GiveGuarantee => "Unabhängigkeit garantieren",
        MakeOffer { Kind: OfferKind.Alliance } => "Bündnis anbieten",
        MakeOffer { Kind: OfferKind.NonAggression } => "Nichtangriffspakt anbieten",
        MakeOffer { Kind: OfferKind.StatusQuoPeace } => "Frieden: besetzte Gebiete zurück",
        MakeOffer { Kind: OfferKind.ConquestPeace } => "Frieden: jeder behält Besetztes",
        CancelTreaty { Kind: TreatyKind.Alliance } => "Bündnis kündigen",
        CancelTreaty { Kind: TreatyKind.Guarantee } => "Garantie zurückziehen",
        CancelTreaty { Kind: TreatyKind.NonAggression } => "Nichtangriffspakt kündigen",
        _ => throw new ArgumentException($"{command} has no button.", nameof(command)),
    };

    /// <summary>What a defeated country owes.</summary>
    public static string Duty(PeaceDuty duty) => string.Join(" und ", new[]
    {
        duty.Percent > 0 ? $"{duty.Percent} % der Steuern" : null,
        duty.IsDisarmed ? "abgerüstet" : null,
    }.OfType<string>()) + $" (bis {Date(duty.Until)})";

    /// <summary>What the ground is like.</summary>
    public static string Ground(GroundCondition ground) => ground switch
    {
        GroundCondition.Mud => "Schlamm",
        GroundCondition.Snow => "Schnee und Frost",
        _ => "trocken",
    };

    /// <summary>What a country proposes, after "bietet dir".</summary>
    public static string Proposal(OfferKind kind) => kind switch
    {
        OfferKind.Alliance => "ein Bündnis an",
        OfferKind.NonAggression => "einen Nichtangriffspakt an",
        OfferKind.StatusQuoPeace => "Frieden an. Beide geben besetzte Gebiete zurück",
        _ => "Frieden an. Beide behalten, was sie besetzt haben, nur Hauptstädte kehren zurück",
    };

    /// <summary>Why a country likes or dislikes another one, seen from the first one.</summary>
    public static string Reason(RelationReasonKind kind) => kind switch
    {
        RelationReasonKind.War => "Krieg",
        RelationReasonKind.HoldsHomeland => "hält Heimatgebiet",
        RelationReasonKind.Rival => "Rivale um die Vormacht",
        RelationReasonKind.Conqueror => "Eroberer fremder Länder",
        RelationReasonKind.Attacked => "früherer Überfall",
        RelationReasonKind.Conquered => "frühere Besatzung",
        RelationReasonKind.BrokenTreaty => "gekündigter Vertrag",
        RelationReasonKind.Fought => "früherer Krieg",
        RelationReasonKind.Alliance => "Bündnis",
        RelationReasonKind.Treaty => "Vertrag",
        RelationReasonKind.Ideology => "Weltanschauung der Regierungen",
        RelationReasonKind.CommonEnemy => "gemeinsamer Feind",
        RelationReasonKind.CommonRival => "gemeinsamer Rivale",
        RelationReasonKind.Favoured => "frühere Freundlichkeit",
        RelationReasonKind.Devastated => "Atomschlag gegen das Land",
        RelationReasonKind.Appalled => "Einsatz von Atomwaffen",
        RelationReasonKind.Meddled => "Hilfe für Gegner",
        RelationReasonKind.Offended => "früherer Streit",
        _ => "Hilfe im Krieg",
    };

    /// <summary>The name for a relation, for example "feindlich (-45)".</summary>
    public static string Relation(int points) => (points switch
    {
        <= -40 => "feindlich",
        <= -15 => "angespannt",
        < 15 => "neutral",
        < 40 => "freundlich",
        _ => "eng",
    }) + $" ({Signed(points)})";

    /// <summary>The colour that goes with <see cref="Relation"/>.</summary>
    public static Color? RelationColor(int points) => points switch
    {
        <= -40 => Sheet.Bad,
        <= -15 => Sheet.Warning,
        >= 15 => Sheet.Good,
        _ => null,
    };

    /// <summary>Percent per year from new people per 100,000.</summary>
    public static string Growth(int rate) => (rate / 1000.0).ToString("+0.0#;−0.0#;0.0", Numbers) + " % im Jahr";

    /// <summary>A number of thousands of people. Small countries get a decimal.</summary>
    public static string Millions(long thousands) =>
        (thousands / 1000.0).ToString(thousands < 10_000 ? "N1" : "N0", Numbers) + " Mio.";

    /// <summary>A number with its sign.</summary>
    public static string Signed(int number) => number.ToString("+0;−0;0", CultureInfo.InvariantCulture);

    /// <summary>What a wing of aircraft does.</summary>
    public static string Mission(AirMission mission) => mission switch
    {
        AirMission.Superiority => "Luftkampf",
        AirMission.GroundSupport => "Erdkampf",
        AirMission.Bombing => "Fabriken bombardieren",
        AirMission.NavalStrike => "Schiffe angreifen",
        _ => "Ruhe",
    };

    /// <summary>A part of the technology tree.</summary>
    public static string Branch(ResearchBranch branch) => branch switch
    {
        ResearchBranch.Industry => "Industrie",
        ResearchBranch.Resources => "Energie",
        ResearchBranch.Electronics => "Elektronik",
        ResearchBranch.Infantry => "Infanterie",
        ResearchBranch.Armor => "Panzer",
        ResearchBranch.Weapons => "Waffen",
        ResearchBranch.Air => "Luftwaffe",
        ResearchBranch.Tactics => "Taktik",
        _ => "Marine",
    };

    /// <summary>What a technology improves.</summary>
    public static string EffectName(ResearchEffect effect) => effect.Kind switch
    {
        ResearchEffectKind.Attack => $"Angriff{For(effect.Units)}",
        ResearchEffectKind.Defense => $"Abwehr{For(effect.Units)}",
        ResearchEffectKind.Speed => $"Tempo{For(effect.Units)}",
        ResearchEffectKind.Industry => "Leistung der Fabriken",
        ResearchEffectKind.Extraction => "Förderung",
        ResearchEffectKind.Construction => "Tempo beim Fabrikbau",
        ResearchEffectKind.Recovery => "Erholung der Truppen",
        ResearchEffectKind.CombinedArms => "Angriff gemischter Truppen",
        ResearchEffectKind.Encirclement => "Angriff je weiterer Richtung",
        ResearchEffectKind.Pack => "Seekampf je weiterem Geschwader",
        ResearchEffectKind.Outnumbered => "Abwehr in Unterzahl",
        ResearchEffectKind.Warheads => "Sprengkraft der Atomwaffen",
        ResearchEffectKind.Missiles => "Reichweite der Atomwaffen",
        ResearchEffectKind.SecondStrike => "Sicher versteckte Atomwaffen",
        ResearchEffectKind.Interception => "Abgefangene Atomraketen",
        _ => "Forschung",
    };

    /// <summary>How much a technology improves something.</summary>
    public static string EffectValue(ResearchEffect effect) =>
        effect.Kind == ResearchEffectKind.Missiles ? "ganze Welt" : $"+{effect.Percent} %";

    /// <summary>When a tactic works, or null for improvements that always do.</summary>
    public static string? Situation(ResearchEffectKind kind) => kind switch
    {
        ResearchEffectKind.Recovery => "Wirkt, solange eine Division nicht kämpft: Sie findet schneller wieder zu ihrer Ordnung.",
        ResearchEffectKind.CombinedArms => "Wirkt nur, wenn mindestens zwei Arten gemeinsam angreifen: Infanterie, Panzer oder Fernwaffen.",
        ResearchEffectKind.Encirclement => "Wirkt nur, wenn der Angriff aus mehreren Provinzen zugleich kommt. Es zählen bis zu drei weitere Richtungen.",
        ResearchEffectKind.Pack => "Wirkt nur auf See, wenn mehrere eigene Geschwader zusammen kämpfen. Es zählen bis zu fünf weitere.",
        ResearchEffectKind.Warheads => "100 % entsprechen den ersten Atombomben von 1945. Danach kannst du unter „Wirtschaft und Heer“ ein Atomprogramm beginnen.",
        ResearchEffectKind.SecondStrike => "Dieser Anteil übersteht jeden Angriff und kann danach zurückschlagen.",
        ResearchEffectKind.Outnumbered => "Wirkt nur, wenn weniger Divisionen verteidigen als angreifen.",
        _ => null,
    };

    private static string For(UnitClass? units) => units switch
    {
        null => " aller Truppen",
        UnitClass.Infantry => " der Infanterie",
        UnitClass.Armor => " der Panzer",
        UnitClass.Artillery => " der Fernwaffen",
        UnitClass.Air => " der Flugzeuge",
        _ => " der Marine",
    };

    /// <summary>A date such as 01.09.1939.</summary>
    public static string Date(GameTime time) => time.ToDateTime().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    /// <summary>The text of a box beside its mark is dark by default, which cannot be read on a panel.</summary>
    public static void Lighten(CheckBox box)
    {
        foreach (var state in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color" })
        {
            box.AddThemeColorOverride(state, Sheet.Muted);
        }
    }

    /// <summary>Adds a button that never takes the keyboard focus, so that the space bar keeps working as pause key.</summary>
    public static Button AddButton(Container parent, string text, Action pressed, string tooltip = "")
    {
        var button = new Button { Text = text, TooltipText = tooltip, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    private static CultureInfo CreateNumberFormat()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberGroupSeparator = ".";
        culture.NumberFormat.NumberDecimalSeparator = ",";
        return culture;
    }
}
