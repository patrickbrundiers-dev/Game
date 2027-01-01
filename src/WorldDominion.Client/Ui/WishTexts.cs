using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>German texts about what allies ask each other for.</summary>
internal static class WishTexts
{
    /// <summary>What a wish is about, as a title.</summary>
    public static string Name(GameSession session, AllyWish wish) => wish.Kind switch
    {
        WishKind.Arms => $"Waffen für {session.GetCountry(wish.From).Definition.Name}",
        WishKind.Landing => $"Landung in {Place(session, wish)}",
        WishKind.Fortification => $"Festung in {Place(session, wish)}",
        WishKind.Factory => $"Fabrik in {Place(session, wish)}",
        WishKind.Division => "Starke Division",
        WishKind.Squadron => "Kriegsschiffe",
        _ => "Flugzeuge",
    };

    /// <summary>What an ally wants from the player, as a sentence.</summary>
    public static string Request(GameSession session, AllyWish wish)
    {
        var ally = Ally(session, wish.From);
        return wish.Kind switch
        {
            WishKind.Arms => $"{ally} bittet dich um Waffen: {wish.Percent} % deiner Fabrikarbeit für den Staat, ein Jahr lang.",
            WishKind.Landing => $"{ally} will mit dir zusammen in {Place(session, wish)} landen. Der Tag ist {AllyWish.LandingDays} Tage nach deiner Zusage. "
                + "Deine Divisionen schickst du selbst. Wer nicht kommt, verärgert den anderen.",
            WishKind.Fortification => $"{ally} bittet dich, in {Place(session, wish)} die Festung auszubauen. Nach der Zusage steht sie vorn auf deiner Bauliste.",
            WishKind.Factory => $"{ally} bittet dich, in {Place(session, wish)} eine Fabrik zu bauen. Nach der Zusage steht sie vorn auf deiner Bauliste.",
            _ => $"{ally} bittet dich um mehr Kampfkraft: {Name(session, wish)}. Nach der Zusage steht der Auftrag vorn in deiner Warteschlange.",
        };
    }

    /// <summary>How an agreement or a wish stands.</summary>
    public static string State(GameSession session, AllyWish wish) => wish switch
    {
        { State: WishState.Pending } => $"Antwort bis {Texts.Date(wish.Until)}",
        { State: WishState.Declined } => $"abgelehnt, neue Bitte ab {Texts.Date(wish.Until)}",
        { Kind: WishKind.Arms } => $"{wish.Percent} % der Arbeit bis {Texts.Date(wish.Until)}",
        { Kind: WishKind.Landing } => $"am {Texts.Date(wish.Start!.Value)}, {Coming(session, wish)}",
        _ => $"zugesagt, neue Bitte ab {Texts.Date(wish.Until)}",
    };

    /// <summary>What the player has to know about an event, if it has to do with the player's agreements.</summary>
    public static (string Text, NewsTone Tone)? Describe(GameSession session, GameEvent happened)
    {
        var player = session.Player;
        switch (happened)
        {
            case WishMade { Wish: var wish } when wish.From == player:
                return ($"{Ally(session, wish.To)} prüft deine Bitte: {Name(session, wish)}.", NewsTone.Neutral);
            case WishAnswered { Wish: var wish } answered when wish.From == player:
                return wish.State == WishState.Declined
                    ? ($"{Ally(session, wish.To)} lehnt ab: {Name(session, wish)}.{Reason(answered.Reason)}", NewsTone.Bad)
                    : ($"{Ally(session, wish.To)} sagt zu: {Name(session, wish)}{Day(wish)}.", NewsTone.Good);
            case WishAnswered { Wish: { Kind: WishKind.Landing, State: WishState.Granted } wish } when wish.To == player:
                return ($"Abgemacht: {Name(session, wish)}{Day(wish)}.", NewsTone.Good);
            case LandingNear { Wish: var wish } when Concerns(wish):
                return ($"In {AllyWish.ReminderDays} Tagen ist der Tag der {Name(session, wish)} mit {Dative(session, Partner(wish))}. Schick deine Divisionen rechtzeitig los.", NewsTone.Neutral);
            case WishEnded { Wish: var wish } ended when Concerns(wish):
                return Describe(session, ended, wish);
            default:
                return null;
        }

        bool Concerns(AllyWish wish) => wish.From == player || wish.To == player;

        CountryId Partner(AllyWish wish) => wish.From == player ? wish.To : wish.From;
    }

    private static (string Text, NewsTone Tone) Describe(GameSession session, WishEnded ended, AllyWish wish)
    {
        var partner = wish.From == session.Player ? wish.To : wish.From;
        var what = Name(session, wish);
        return ended.End switch
        {
            WishEnd.Fulfilled when wish.Kind == WishKind.Landing => ($"Ihr wart beide zur Stelle: {what}. Das stärkt euer Bündnis.", NewsTone.Good),
            WishEnd.Fulfilled => ($"Die Abmachung mit {Dative(session, partner)} ist erfüllt: {what}.", NewsTone.Neutral),
            WishEnd.Broken when ended.By == session.Player => ($"Du hast dein Wort nicht gehalten: {what}. {Ally(session, partner)} ist verärgert.", NewsTone.Bad),
            WishEnd.Broken => ($"{Ally(session, partner)} hat sein Wort nicht gehalten: {what}.", NewsTone.Bad),
            WishEnd.CalledOff when ended.By == session.Player => ($"Du hast abgesagt: {what}.", NewsTone.Neutral),
            WishEnd.CalledOff => ($"{Ally(session, partner)} sagt ab: {what}.", NewsTone.Bad),
            WishEnd.Lapsed when wish.State == WishState.Pending => ($"Die Bitte blieb ohne Antwort: {what}.", NewsTone.Neutral),
            WishEnd.Lapsed => ($"Keiner von euch ist gekommen: {what}. Die Abmachung ist hinfällig.", NewsTone.Neutral),
            _ => ($"Die Abmachung mit {Dative(session, partner)} hat sich erledigt: {what}.", NewsTone.Neutral),
        };
    }

    private static string Reason(WishRefusal? reason) => reason switch
    {
        WishRefusal.Distrust => " Das Land traut dir nicht genug.",
        WishRefusal.OwnNeed => " Das Land braucht alles selbst.",
        WishRefusal.NoTroops => " Dem Land fehlen Divisionen oder Transporter dafür.",
        WishRefusal.TooDangerous => " Auch zusammen wärt ihr dort zu schwach.",
        WishRefusal.NoUse => " Das Land sieht darin keinen Nutzen.",
        _ => string.Empty,
    };

    private static string Coming(GameSession session, AllyWish wish)
    {
        var (own, ally) = wish.From == session.Player ? (wish.HasFromCome, wish.HasToCome) : (wish.HasToCome, wish.HasFromCome);
        return (own, ally) switch
        {
            (true, true) => "beide unterwegs",
            (true, false) => "nur du bist unterwegs",
            (false, true) => "nur dein Partner ist unterwegs",
            _ => "noch keiner unterwegs",
        };
    }

    private static string Day(AllyWish wish) => wish.Start is { } start ? $" am {Texts.Date(start)}" : string.Empty;

    private static string Place(GameSession session, AllyWish wish) => session.GetProvince(wish.Province!.Value).Definition.Name;

    private static string Ally(GameSession session, CountryId id) => session.GetCountry(id).Definition.Name;

    private static string Dative(GameSession session, CountryId id) => Phrases.Dative(session.GetCountry(id).Definition);
}
