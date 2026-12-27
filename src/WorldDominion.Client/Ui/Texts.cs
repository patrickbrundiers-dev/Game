using System.Globalization;
using Godot;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>German texts and small controls that several panels share.</summary>
internal static class Texts
{
    /// <summary>The game runs with invariant globalization, so the German separators are set here.</summary>
    public static readonly CultureInfo Numbers = CreateNumberFormat();

    /// <summary>Strength or organisation as a number from 0 to 100.</summary>
    public static int Percent(int condition) => condition * 100 / DivisionCondition.Full;

    /// <summary>Work is counted in thousandths of a factory day.</summary>
    public static string Work(long thousandths) => (thousandths / 1000.0).ToString("N1", Numbers);

    /// <summary>A number without decimals.</summary>
    public static string Whole(double number) => number.ToString("N0", Numbers);

    /// <summary>Money and stores are counted in thousandths, but nobody needs to see fractions of them.</summary>
    public static string Thousandths(long thousandths) => Whole(Math.Floor(thousandths / 1000.0));

    /// <summary>Why a command was refused.</summary>
    public static string Refusal(CommandResult result) => result switch
    {
        CommandResult.NotYourDivision => "Diese Division gehört dir nicht.",
        CommandResult.NoAccess => "Deine Truppen dürfen diese Provinz nicht betreten. Dafür brauchst du ein Bündnis oder einen Krieg.",
        CommandResult.NoPath => "Dorthin führt kein Weg über Land.",
        CommandResult.Retreating => "Diese Division zieht sich zurück und nimmt keine Befehle an.",
        CommandResult.QueueFull => "Die Warteschlange ist voll.",
        CommandResult.ChangedRecently => "Die Wirtschaft lässt sich nur alle 90 Tage umstellen.",
        CommandResult.NotYourProvince => "Bauen kannst du nur in eigenen, nicht besetzten Provinzen.",
        CommandResult.NoRoom => "In dieser Provinz ist kein Platz für weitere Fabriken.",
        CommandResult.AlreadyAtWar => "Ihr seid schon im Krieg.",
        CommandResult.TreatyInForce => "Ein Vertrag zwischen euch steht dem entgegen.",
        CommandResult.PartnerAtWar => "Ein Bündnis lässt sich im Krieg nicht kündigen.",
        CommandResult.AlreadyOffered => "Dein Angebot liegt schon vor.",
        CommandResult.NoSuchOffer => "Das Angebot gilt nicht mehr.",
        _ => "Der Befehl ist nicht möglich.",
    };

    /// <summary>What a step in the info panel is called on its button.</summary>
    public static string Action(GameCommand command) => command switch
    {
        BuildFactory => "Fabrik bauen",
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

    /// <summary>What a country proposes, after "bietet dir".</summary>
    public static string Proposal(OfferKind kind) => kind switch
    {
        OfferKind.Alliance => "ein Bündnis an",
        OfferKind.NonAggression => "einen Nichtangriffspakt an",
        OfferKind.StatusQuoPeace => "Frieden an. Beide geben besetzte Gebiete zurück",
        _ => "Frieden an. Beide behalten, was sie besetzt haben, nur Hauptstädte kehren zurück",
    };

    /// <summary>A date such as 01.09.1939.</summary>
    public static string Date(GameTime time) => time.ToDateTime().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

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
