using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>What the player's country and its allies have agreed on, and what the player can ask them for.</summary>
internal sealed partial class WishPage : VBoxContainer
{
    private static readonly (WishKind Kind, string Name, string Help)[] Kinds =
    [
        (WishKind.Arms, "Waffen", "Der Verbündete soll ein Jahr lang 10 % seiner Fabrikarbeit für den Staat in Waffen für dich stecken"),
        (WishKind.Division, "Division", "Der Verbündete soll als Nächstes seine stärkste Division aufstellen"),
        (WishKind.Squadron, "Schiffe", "Der Verbündete soll als Nächstes sein stärkstes Geschwader Kriegsschiffe bauen"),
        (WishKind.Wing, "Flugzeuge", "Der Verbündete soll als Nächstes sein stärkstes Geschwader Flugzeuge bauen"),
    ];

    private readonly Action<Func<CountryId, GameCommand>> _choose;
    private readonly Sheet _agreements;
    private readonly Button _callOff;
    private readonly VBoxContainer _allies = new();
    private readonly Label _help;
    private readonly List<AllyRow> _rows = [];
    private GameSession? _last;
    private CountryId? _partner;

    public WishPage(float width, Action<Func<CountryId, GameCommand>> choose)
    {
        _choose = choose;
        AddThemeConstantOverride("separation", 8);
        AddChild(_agreements = new Sheet(width));
        _callOff = Texts.AddButton(this, "Landung absagen", CallOff, "Weniger als zehn Tage vorher verärgert das deinen Partner");
        _callOff.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _allies.AddThemeConstantOverride("separation", 4);
        AddChild(_allies);
        Sheet.AddSection(_allies, "Verbündete um etwas bitten");
        _help = new Label
        {
            ThemeTypeVariation = "NoteLabel",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(width, 0),
        };
        _allies.AddChild(_help);
        VisibilityChanged += () =>
        {
            if (_last is not null)
            {
                Refresh(_last);
            }
        };
    }

    /// <summary>Shows the current state.</summary>
    public void Refresh(GameSession session)
    {
        _last = session;
        if (!IsVisibleInTree())
        {
            return;
        }

        var player = session.Player;
        AllyWish[] wishes = [.. session.WishesOfPlayer];
        _agreements.Show([.. DescribeAgreements(session, wishes)]);
        _partner = wishes.Where(wish => wish is { Kind: WishKind.Landing, State: WishState.Granted })
            .Select(wish => (CountryId?)(wish.From == player ? wish.To : wish.From)).FirstOrDefault();
        _callOff.Visible = _partner is not null;

        // The list keeps its order, so that no button moves away under the mouse.
        CountryId[] allies = [.. session.GetCountry(player).Treaties.Where(treaty => treaty.Kind == TreatyKind.Alliance)
            .Select(treaty => treaty.First == player ? treaty.Second : treaty.First)
            .OrderBy(ally => session.GetCountry(ally).Definition.Name, StringComparer.Ordinal)];
        _help.Text = allies.Length == 0
            ? "Dein Land hat keine Verbündeten. Ein Bündnis bietest du an, wenn du auf der Karte ein Land auswählst."
            : "Ein Verbündeter antwortet nach einigen Tagen. Um eine Festung oder Fabrik bittest du auf der Karte in einer seiner Provinzen, "
                + "um eine gemeinsame Landung an einer Küste eures Gegners.";
        while (_rows.Count < allies.Length)
        {
            var row = new AllyRow(command => _choose(_ => command));
            _allies.AddChild(row);
            _rows.Add(row);
        }

        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].Visible = i < allies.Length;
            if (i < allies.Length)
            {
                _rows[i].Show(session, allies[i]);
            }
        }
    }

    private static IEnumerable<SheetLine> DescribeAgreements(GameSession session, AllyWish[] wishes)
    {
        yield return new(LineKind.Section, "Abmachungen und Bitten");
        foreach (var wish in wishes.OrderBy(wish => wish.State == WishState.Declined).ThenBy(wish => wish.Until))
        {
            var isOwn = wish.From == session.Player;
            var partner = session.GetCountry(isOwn ? wish.To : wish.From).Definition;
            yield return new(
                LineKind.Row,
                $"{(isOwn ? $"Du an {Phrases.Accusative(partner)}" : $"Von {Phrases.Dative(partner)}")}: {WishTexts.Name(session, wish)}",
                WishTexts.State(session, wish),
                wish.State switch { WishState.Granted => Sheet.Good, WishState.Declined => Sheet.Muted, _ => Sheet.Warning });
        }

        if (wishes.Length == 0)
        {
            yield return new(LineKind.Text, "Zurzeit keine.", Color: Sheet.Muted);
        }
    }

    private void CallOff()
    {
        if (_partner is { } partner)
        {
            _choose(player => new CallOffLanding(player, partner));
        }
    }

    /// <summary>An ally with everything that it can be asked for without choosing a place.</summary>
    private sealed partial class AllyRow : HBoxContainer
    {
        private const int NameWidth = 250;
        private const int StateWidth = 110;

        private readonly Label _name = new() { CustomMinimumSize = new Vector2(NameWidth, 0), ClipText = true, MouseFilter = MouseFilterEnum.Stop };
        private readonly Label _attitude = new() { CustomMinimumSize = new Vector2(StateWidth, 0) };
        private readonly Button[] _buttons;
        private CountryId _ally;
        private CountryId _player;

        public AllyRow(Action<GameCommand> choose)
        {
            AddThemeConstantOverride("separation", 8);
            AddChild(_name);
            AddChild(_attitude);
            _buttons = [.. Kinds.Select(kind => Texts.AddButton(this, kind.Name, () => choose(Ask(kind.Kind))))];
        }

        public void Show(GameSession session, CountryId ally)
        {
            (_ally, _player) = (ally, session.Player);
            _name.Text = _name.TooltipText = session.GetCountry(ally).Definition.Name;
            var points = session.GetRelation(ally, session.Player).Points;
            (_attitude.Text, _attitude.Modulate) = (Texts.Relation(points), Texts.RelationColor(points) ?? Colors.White);
            for (var i = 0; i < Kinds.Length; i++)
            {
                var check = session.CheckWish(Ask(Kinds[i].Kind));
                _buttons[i].Disabled = check != CommandResult.Accepted;
                _buttons[i].TooltipText = check == CommandResult.Accepted ? Kinds[i].Help : Texts.WishRefusal(check);
            }
        }

        private MakeWish Ask(WishKind kind) => new(_player, _ally, kind, Percent: kind == WishKind.Arms ? AllyWish.UsualPercent : 0);
    }
}
