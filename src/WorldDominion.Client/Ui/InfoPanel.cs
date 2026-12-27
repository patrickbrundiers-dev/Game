using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Shows facts about the selected province and its country, and lets the player declare war.</summary>
public partial class InfoPanel : PanelContainer
{
    private RichTextLabel _text = null!;
    private Button _war = null!;
    private CountryId? _country;
    private bool _isConfirming;

    /// <summary>Raised when the player has confirmed a declaration of war.</summary>
    public event Action<CountryId>? WarDeclared;

    public override void _Ready()
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        AddChild(column);
        _text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, CustomMinimumSize = new Vector2(360, 0) };
        column.AddChild(_text);
        _war = Texts.AddButton(column, string.Empty, OnWarPressed);
    }

    /// <summary>Fills and shows the panel.</summary>
    public void ShowProvince(GameSession session, ProvinceId id)
    {
        var province = session.GetProvince(id);
        var country = session.GetCountry(province.Owner);
        var definition = country.Definition;
        if (_country != province.Owner || !Visible)
        {
            _country = province.Owner;
            _isConfirming = false;
        }

        string Name(CountryId other) => session.GetCountry(other).Definition.Name;
        var occupied = province.Controller == province.Owner ? string.Empty : $"\nBesetzt von: {Name(province.Controller)}";
        var war = country.Enemies.Count == 0
            ? string.Empty
            : $"\n[color=#e0705f]Im Krieg mit: {string.Join(", ", country.Enemies.Select(Name))}[/color]"
                + $"\nBis zur Kapitulation: {country.SurrenderPercent} %";
        _text.Text = $"""
            [font_size=22][b]{definition.Name}[/b][/font_size]
            {definition.OfficialName}

            Regierungsform: {definition.Government}
            Hauptstadt: {definition.Capital.Name}
            Provinzen: {country.ProvinceCount.ToString("N0", Texts.Numbers)}
            Fläche: {country.AreaSquareKilometres.ToString("N0", Texts.Numbers)} km²
            Fabriken: {country.Economy.Industry}
            Divisionen: {country.DivisionCount}{war}

            [b]Ausgewählt: {province.Definition.Name}[/b]
            Fläche: {province.Definition.AreaSquareKilometres.ToString("N0", Texts.Numbers)} km², Fabriken: {province.Definition.Industry}{occupied}
            """;
        _war.Visible = province.Owner != session.Player && !session.IsAtWar(session.Player, province.Owner)
            && session.GetCountry(session.Player).ProvinceCount > 0;
        _war.Text = _isConfirming ? $"Wirklich Krieg gegen {definition.Name}?" : "Krieg erklären";
        Show();
    }

    private void OnWarPressed()
    {
        // A war cannot be taken back, so one click is not enough.
        if (!_isConfirming)
        {
            _isConfirming = true;
            _war.Text = "Wirklich Krieg erklären?";
            return;
        }

        _isConfirming = false;
        WarDeclared?.Invoke(_country!.Value);
    }
}
