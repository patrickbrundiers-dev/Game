using System.Globalization;
using Godot;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Shows facts about the selected province and its country.</summary>
public partial class InfoPanel : PanelContainer
{
    private static readonly CultureInfo NumberFormat = CreateNumberFormat();

    private RichTextLabel _text = null!;

    public override void _Ready() => _text = GetNode<RichTextLabel>("Text");

    /// <summary>Fills and shows the panel.</summary>
    public void ShowProvince(ProvinceInfo province, CountryInfo country)
    {
        var definition = country.Definition;
        _text.Text = $"""
            [font_size=22][b]{definition.Name}[/b][/font_size]
            {definition.OfficialName}

            Regierungsform: {definition.Government}
            Hauptstadt: {definition.Capital.Name}
            Provinzen: {country.ProvinceCount.ToString("N0", NumberFormat)}
            Fläche: {country.AreaSquareKilometres.ToString("N0", NumberFormat)} km²
            {(definition.Playable ? "Spielbar" : "Nicht spielbar")}

            [b]Ausgewählt: {province.Definition.Name}[/b]
            Fläche: {province.Definition.AreaSquareKilometres.ToString("N0", NumberFormat)} km²
            """;
        Show();
    }

    private static CultureInfo CreateNumberFormat()
    {
        // The game runs with invariant globalization, so the German separators are set here.
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberGroupSeparator = ".";
        culture.NumberFormat.NumberDecimalSeparator = ",";
        return culture;
    }
}
