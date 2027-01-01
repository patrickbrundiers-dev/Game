using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Shows proposals of other countries, one after the other, until the player has answered them.</summary>
public partial class OfferPanel : PanelContainer
{
    private TitleBar _title = null!;
    private Label _text = null!;
    private DiplomaticOffer _offer;
    private AllyWish? _wish;

    /// <summary>Raised with the proposal and whether the player accepts it.</summary>
    public event Action<DiplomaticOffer, bool>? Answered;

    /// <summary>Raised with the wish of an ally and whether the player grants it.</summary>
    public event Action<AllyWish, bool>? WishAnswered;

    public override void _Ready()
    {
        (_title, var column) = TitleBar.AddTo(this, "Angebot");
        _text = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(332, 0) };
        column.AddChild(_text);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        column.AddChild(row);
        Texts.AddButton(row, "Annehmen", () => Answer(true));
        Texts.AddButton(row, "Ablehnen", () => Answer(false));
    }

    private void Answer(bool accept)
    {
        if (_wish is { } wish)
        {
            WishAnswered?.Invoke(wish, accept);
        }
        else
        {
            Answered?.Invoke(_offer, accept);
        }
    }

    /// <summary>Shows the first open proposal, if there is one.</summary>
    public void Refresh(GameSession session)
    {
        DiplomaticOffer[] offers = [.. session.OffersToPlayer];
        AllyWish[] wishes = [.. session.WishesOfPlayer.Where(wish => wish.To == session.Player && wish.State == WishState.Pending)];
        Visible = offers.Length + wishes.Length > 0;
        if (!Visible)
        {
            return;
        }

        var left = offers.Length + wishes.Length - 1;
        var more = left > 0 ? $"\nWeitere Angebote und Bitten: {left}" : string.Empty;
        _wish = offers.Length > 0 ? null : wishes[0];
        if (_wish is { } wish)
        {
            _title.Show("Bitte eines Verbündeten", session.GetCountry(wish.From).Definition);
            _text.Text = $"{WishTexts.Request(session, wish)}\nAntwort bis {Texts.Date(wish.Until)}.{more}";
            return;
        }

        _offer = offers[0];
        var end = _offer.Until is { } until ? $" bis {Texts.Date(until)}" : string.Empty;
        _title.Show("Angebot", session.GetCountry(_offer.From).Definition);
        _text.Text = $"{session.GetCountry(_offer.From).Definition.Name} bietet dir {Texts.Proposal(_offer.Kind)}{end}.\n"
            + $"Gültig bis {Texts.Date(_offer.Expires)}.{more}";
    }
}
