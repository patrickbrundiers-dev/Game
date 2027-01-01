using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>The nuclear programme of the player's country, the arsenals of the others, and what strikes have left behind.</summary>
internal sealed partial class NuclearPage : VBoxContainer
{
    private const int Step = 2;

    private readonly Action<Func<CountryId, GameCommand>> _choose;
    private readonly Sheet _program;
    private readonly HBoxContainer _controls = new();
    private readonly Label _share = new() { CustomMinimumSize = new Vector2(230, 0), HorizontalAlignment = HorizontalAlignment.Center };
    private readonly Button _less;
    private readonly Button _more;
    private readonly Button _scrap;
    private readonly CheckBox _retaliation;
    private readonly Sheet _world;
    private GameSession? _last;
    private NuclearForce _force;

    public NuclearPage(float width, Action<Func<CountryId, GameCommand>> choose)
    {
        _choose = choose;
        AddThemeConstantOverride("separation", 8);
        AddChild(_program = new Sheet(width));
        _controls.AddThemeConstantOverride("separation", 6);
        AddChild(_controls);
        _less = Texts.AddButton(_controls, "−", () => SetPercent(-Step));
        _controls.AddChild(_share);
        _more = Texts.AddButton(_controls, "+", () => SetPercent(Step));
        _controls.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _scrap = Texts.AddButton(_controls, "Sprengkopf abrüsten", () => _choose(country => new ScrapWarheads(country, 1)));
        _scrap.TooltipText = "Zerlegt einen Sprengkopf für immer und spart seinen Unterhalt";
        _retaliation = new CheckBox { Text = "Bei einem Atomschlag gegen dein Land sofort zurückschlagen", FocusMode = FocusModeEnum.None };
        Texts.Lighten(_retaliation);
        _retaliation.Pressed += () =>
        {
            var wanted = _retaliation.ButtonPressed;
            _choose(country => new SetRetaliation(country, wanted));
        };
        AddChild(_retaliation);
        AddChild(_world = new Sheet(width));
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

        var own = session.GetNuclear(session.Player);
        _force = own.Force;
        _program.Show([.. DescribeProgram(own)]);
        _controls.Visible = own.CanBuild || _force.Percent > 0 || _force.Warheads > 0;
        _share.Text = $"Arbeit für das Programm: {_force.Percent} %";
        _share.TooltipText = "Anteil an der Fabrikarbeit für den Staat";
        Show(_less, session, _force.Percent == 0 ? null : -Step);
        Show(_more, session, _force.Percent == NuclearForce.MostPercent ? null : Step);
        _scrap.Visible = _force.Warheads > 0;
        _retaliation.Visible = _force.Warheads > 0;
        _retaliation.SetPressedNoSignal(_force.Retaliates);
        _world.Show([.. DescribeWorld(session)]);
    }

    private static IEnumerable<SheetLine> DescribeProgram(NuclearInfo own)
    {
        yield return new(LineKind.Section, "Dein Atomprogramm");
        if (!own.CanBuild && own.Force.Warheads == 0)
        {
            yield return new(
                LineKind.Text,
                own.Yield == 0
                    ? "Dafür braucht dein Land die Technologie „Atombombe“ aus dem Zweig Waffen."
                    : "Der Friedensvertrag verbietet deinem Land solche Waffen.",
                Color: Sheet.Muted);
            yield break;
        }

        yield return new(
            LineKind.Text,
            "Atomwaffen schützen vor allem dadurch, dass niemand sie herausfordern will. Wer sie einsetzt, tötet Zehntausende und wird überall verachtet.",
            Color: Sheet.Muted);
        yield return new(LineKind.Row, "Sprengköpfe", Texts.Whole(own.Force.Warheads));
        var percent = (int)(own.Force.Work * 100 / own.Needed);
        yield return new(
            LineKind.Meter,
            own.Force.HasPlants ? "Nächster Sprengkopf" : "Werke für den Spaltstoff",
            own.WorkPerDay == 0 ? "ruht" : $"{percent} %, noch {Texts.Whole(Math.Ceiling((own.Needed - own.Force.Work) / (double)own.WorkPerDay))} Tage",
            Sheet.Warning,
            percent);
        yield return new(LineKind.Row, "Arbeit am Tag", $"{Texts.Thousandths(own.WorkPerDay)} Fabriktage, dazu Unterhalt {Texts.Thousandths(own.Upkeep)}");
        yield return new(LineKind.Row, "Sprengkraft", $"das {(own.Yield / 100.0).ToString("0.#", Texts.Numbers)}-Fache der Bomben von 1945");
        yield return new(LineKind.Row, "Träger", own.HasMissiles ? "Raketen, sie erreichen jeden Ort" : "schwere Bomber in Reichweite", own.HasMissiles ? Sheet.Good : null);
        yield return new(LineKind.Row, "Übersteht einen Erstschlag", $"{own.SecondStrike} % sind sicher versteckt", own.SecondStrike < 50 ? Sheet.Warning : Sheet.Good);
        yield return new(LineKind.Row, "Abwehr fremder Raketen", own.Interception == 0 ? "keine" : $"fängt {own.Interception} % ab");
        if (own.Force.Shock > 0)
        {
            yield return new(LineKind.Meter, "Schock nach Atomschlägen", $"{own.Force.Shock} %", Sheet.Bad, own.Force.Shock);
        }
    }

    private static IEnumerable<SheetLine> DescribeWorld(GameSession session)
    {
        yield return new(LineKind.Section, "Atommächte");
        var powers = session.NuclearPowers.ToArray();
        if (powers.Length == 0)
        {
            yield return new(LineKind.Text, "Noch hat kein Land Atomwaffen.", Color: Sheet.Muted);
        }

        foreach (var power in powers)
        {
            var isHostile = session.IsAtWar(session.Player, power.Country);
            yield return new(
                LineKind.Row,
                session.GetCountry(power.Country).Definition.Name,
                power.Warheads == 1 ? "1 Sprengkopf" : $"{Texts.Whole(power.Warheads)} Sprengköpfe",
                power.Country == session.Player ? Sheet.Good : isHostile ? Sheet.Bad : null);
        }

        if (session.NuclearWinterPercent > 0)
        {
            yield return new(LineKind.Section, "Nuklearer Winter");
            yield return new(LineKind.Meter, "Ruß vor der Sonne", $"{session.NuclearWinterPercent} %", Sheet.Bad, session.NuclearWinterPercent);
            yield return new(LineKind.Text, "In allen Ländern hungern Menschen, und die Fabriken leisten weniger. Der Ruß verschwindet erst nach vielen Jahren.", Color: Sheet.Muted);
        }
    }

    private void SetPercent(int change)
    {
        var percent = Math.Clamp(_force.Percent + change, 0, NuclearForce.MostPercent);
        _choose(country => new SetNuclearProgram(country, percent));
    }

    private void Show(Button button, GameSession session, int? change)
    {
        var check = change is { } step
            ? session.CheckNuclear(new SetNuclearProgram(session.Player, Math.Clamp(_force.Percent + step, 0, NuclearForce.MostPercent)))
            : CommandResult.InvalidValue;
        button.Disabled = check != CommandResult.Accepted;
        button.TooltipText = change is not null && button.Disabled ? Texts.Refusal(check) : string.Empty;
    }
}
