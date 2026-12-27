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

    /// <summary>Raised with the proposal and whether the player accepts it.</summary>
    public event Action<DiplomaticOffer, bool>? Answered;

    public override void _Ready()
    {
        (_title, var column) = TitleBar.AddTo(this, "Angebot");
        _text = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(332, 0) };
        column.AddChild(_text);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        column.AddChild(row);
        Texts.AddButton(row, "Annehmen", () => Answered?.Invoke(_offer, true));
        Texts.AddButton(row, "Ablehnen", () => Answered?.Invoke(_offer, false));
    }

    /// <summary>Shows the first open proposal, if there is one.</summary>
    public void Refresh(GameSession session)
    {
        DiplomaticOffer[] offers = [.. session.OffersToPlayer];
        Visible = offers.Length > 0;
        if (!Visible)
        {
            return;
        }

        _offer = offers[0];
        var more = offers.Length > 1 ? $"\nWeitere Angebote: {offers.Length - 1}" : string.Empty;
        var end = _offer.Until is { } until ? $" bis {Texts.Date(until)}" : string.Empty;
        _title.Show("Angebot", session.GetCountry(_offer.From).Definition);
        _text.Text = $"{session.GetCountry(_offer.From).Definition.Name} bietet dir {Texts.Proposal(_offer.Kind)}{end}.\n"
            + $"Gültig bis {Texts.Date(_offer.Expires)}.{more}";
    }
}
