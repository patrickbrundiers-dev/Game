using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Shows facts about the selected sea zone or province and its country, and lets the player deal with it.</summary>
public partial class InfoPanel : PanelContainer
{
    /// <summary>The end of a treaty is shown this long before.</summary>
    private const int NoticeHours = 90 * 24;

    private const int MostHarbours = 6;

    private RichTextLabel _text = null!;
    private readonly List<GameCommand> _commands = [];
    private VBoxContainer _buttons = null!;
    private CountryId? _country;
    private bool _isConfirming;

    /// <summary>Raised with the step the player has chosen. Declarations of war are confirmed first.</summary>
    public event Action<GameCommand>? ActionChosen;

    public override void _Ready()
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        AddChild(column);
        _text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, CustomMinimumSize = new Vector2(360, 0) };
        column.AddChild(_text);
        _buttons = new VBoxContainer();
        _buttons.AddThemeConstantOverride("separation", 4);
        column.AddChild(_buttons);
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
            Einwohner: {Texts.Whole(country.Economy.Population / 1000.0)} Mio.
            Fabriken: {country.Economy.Industry}
            Divisionen: {country.DivisionCount}, Geschwader: {country.SquadronCount}{war}{DescribeTreaties(country, Name, session.CurrentTime)}

            [b]Ausgewählt: {province.Definition.Name}[/b]
            Fläche: {province.Definition.AreaSquareKilometres.ToString("N0", Texts.Numbers)} km², Einwohner: {Texts.Whole(province.Definition.Population)} Tsd.
            Fabriken: {province.Industry} von höchstens {province.MaxIndustry}{DescribeDeposits(country, province.Definition)}{occupied}
            """;
        ShowActions(session.CanBuildFactory(id) ? [new BuildFactory(session.Player, id)] : [.. session.GetDiplomaticOptions(province.Owner)]);
        Show();

        // A panel grows with its content but never shrinks on its own.
        ResetSize();
    }

    /// <summary>Fills and shows the panel with a sea zone.</summary>
    public void ShowSeaZone(GameSession session, SeaZoneId id)
    {
        var zone = session.GetSeaZone(id);
        var player = session.GetCountry(session.Player);
        var harbours = zone.Definition.Coasts.Select(session.GetProvince).Where(province => province.Controller == session.Player)
            .Select(province => province.Definition.Name).ToArray();
        var state = zone.IsClosed
            ? "[color=#e0705f]Feindliche Schiffe sind hier stärker. Handel und Nachschub kommen nicht durch, Transporter werden angegriffen.[/color]"
            : "Für deine Schiffe offen.";
        var straits = zone.ClosedLinks.Count == 0
            ? string.Empty
            : $"\n[color=#e0b45f]Meerenge für dich gesperrt: {string.Join(", ", zone.ClosedLinks.Select(link => session.GetName(link)))}[/color]";
        _text.Text = $"""
            [font_size=22][b]{zone.Definition.Name}[/b][/font_size]
            Seegebiet

            {state}{straits}

            Eigene und verbündete Geschwader: {zone.FriendlySquadrons}
            Feindliche Geschwader: {zone.HostileSquadrons}
            Eigene Küsten: {(harbours.Length == 0 ? "keine" : string.Join(", ", harbours.Take(MostHarbours)))}{(harbours.Length > MostHarbours ? $" und {harbours.Length - MostHarbours} weitere" : string.Empty)}

            Frei für Truppentransport: {player.FreeTransports} von {player.Transports} Divisionen
            """;
        _country = null;
        ShowActions([]);
        Show();
        ResetSize();
    }

    private static string DescribeDeposits(CountryInfo country, ProvinceDefinition province) => province.Deposits.Count == 0
        ? string.Empty
        : "\nFörderung am Tag: " + string.Join(", ", province.Deposits.Select(deposit =>
            $"{deposit.Amount} {country.Economy.Goods.First(good => good.Definition.Id == deposit.Good).Definition.Name}"));

    private static string DescribeTreaties(CountryInfo country, Func<CountryId, string> name, GameTime now)
    {
        var id = country.Definition.Id;
        return Line("Verbündet mit", treaty => treaty.Kind == TreatyKind.Alliance)
            + Line("Garantiert", treaty => treaty.Kind == TreatyKind.Guarantee && treaty.First == id)
            + Line("Garantiert von", treaty => treaty.Kind == TreatyKind.Guarantee && treaty.Second == id)
            + Line("Nichtangriffspakt", treaty => treaty.Kind == TreatyKind.NonAggression);

        string Line(string title, Func<Treaty, bool> filter)
        {
            var partners = country.Treaties.Where(filter).Select(treaty => name(treaty.First == id ? treaty.Second : treaty.First)
                + (treaty.Until is { } until && until.HoursSinceStart - now.HoursSinceStart <= NoticeHours ? $" (bis {Texts.Date(until)})" : string.Empty)).ToArray();
            return partners.Length == 0 ? string.Empty : $"\n{title}: {string.Join(", ", partners)}";
        }
    }

    /// <summary>
    /// Keeps the buttons as long as the choice stays the same. A button that is replaced between pressing and releasing
    /// the mouse would swallow the click.
    /// </summary>
    private void ShowActions(GameCommand[] commands)
    {
        if (!_commands.SequenceEqual(commands))
        {
            _commands.Clear();
            _commands.AddRange(commands);
            _isConfirming = false;
            foreach (var button in _buttons.GetChildren())
            {
                _buttons.RemoveChild(button);
                button.QueueFree();
            }

            foreach (var command in commands)
            {
                Texts.AddButton(_buttons, Texts.Action(command), () => Choose(command));
            }
        }

        if (commands.Length > 0 && commands[^1] is DeclareWar)
        {
            _buttons.GetChild<Button>(commands.Length - 1).Text = _isConfirming ? "Wirklich Krieg erklären?" : Texts.Action(commands[^1]);
        }
    }

    private void Choose(GameCommand command)
    {
        // A war cannot be taken back, so one click is not enough.
        if (command is DeclareWar && !_isConfirming)
        {
            _isConfirming = true;
            ShowActions([.. _commands]);
            return;
        }

        _isConfirming = false;
        ActionChosen?.Invoke(command);
    }
}
