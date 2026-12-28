using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Domestic politics of the player's country: how satisfied the people are and why, the movements, elections and what can be done.</summary>
internal sealed partial class PoliticsPage : VBoxContainer
{
    private static readonly (DomesticPolicy Policy, string Name, string Help)[] Policies =
    [
        (DomesticPolicy.None, "Nichts tun", "Kostet nichts"),
        (DomesticPolicy.Reforms, "Reformen", "Bessere Löhne und Wohnungen. Die Menschen werden zufriedener"),
        (DomesticPolicy.Propaganda, "Propaganda", "Zeitungen und Radio werben für die Regierung. Sie gewinnt Anhänger"),
        (DomesticPolicy.Repression, "Unterdrückung", "Die Polizei verfolgt Gegner. Ein Umsturz wird seltener, aber die Zufriedenheit sinkt. In einer Demokratie geht das nicht"),
    ];

    private readonly Action<Func<CountryId, GameCommand>> _choose;
    private readonly List<Button> _policies = [];
    private readonly Sheet _state;
    private readonly Sheet _parties;
    private readonly Label _cost;
    private readonly Button _election;
    private readonly Button _form;
    private GovernmentForm _newForm;
    private bool _isSure;
    private (GameSession Session, CountryInfo Country)? _last;

    public PoliticsPage(float width, Action<Func<CountryId, GameCommand>> choose)
    {
        _choose = choose;
        AddThemeConstantOverride("separation", 8);
        AddChild(_state = new Sheet(width));
        Sheet.AddSection(this, "Parteien und Bewegungen");
        AddChild(_parties = new Sheet(width));
        Sheet.AddSection(this, "Was die Regierung tut");
        var policies = new HBoxContainer();
        AddChild(policies);
        foreach (var (policy, name, help) in Policies)
        {
            var button = Texts.AddButton(policies, name, () => _choose(player => new SetDomesticPolicy(player, policy)), help);
            button.ToggleMode = true;
            _policies.Add(button);
        }

        AddChild(_cost = new Label { ThemeTypeVariation = "NoteLabel" });
        var steps = new HBoxContainer();
        AddChild(steps);
        _election = Texts.AddButton(steps, "Neuwahlen ansetzen", () => _choose(player => new CallElection(player)));
        _form = Texts.AddButton(steps, string.Empty, ChangeForm);
        VisibilityChanged += () =>
        {
            _isSure = false;
            if (_last is { } last)
            {
                Refresh(last.Session, last.Country);
            }
        };
    }

    /// <summary>Shows the current numbers.</summary>
    public void Refresh(GameSession session, CountryInfo country)
    {
        // Time may stand still when the player opens the page, so the numbers have to be at hand.
        _last = (session, country);
        if (!IsVisibleInTree() || country.Politics is not { } politics)
        {
            return;
        }

        var state = politics.State;
        ShowState(politics);
        _parties.Show([.. politics.Parties.Select(party => new SheetLine(
            LineKind.Meter,
            party.IsRuling ? $"{party.Name} (regiert)" : party.Name,
            $"{party.Permille / 10} %",
            Color.FromHtml(party.Definition.ColorRgb.ToString("x6", System.Globalization.CultureInfo.InvariantCulture)),
            party.Permille / 10))]);
        for (var i = 0; i < Policies.Length; i++)
        {
            var isChosen = state.Policy == Policies[i].Policy;
            _policies[i].SetPressedNoSignal(isChosen);
            _policies[i].MouseFilter = isChosen ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
            _policies[i].Disabled = Policies[i].Policy == DomesticPolicy.Repression && state.Form == GovernmentForm.Democracy;
        }

        _cost.Text = "Kosten am Tag: " + string.Join(", ", Policies.Skip(1).Select(entry => $"{entry.Name} {Texts.Work(politics.PolicyCosts[(int)entry.Policy])}"));
        _election.Visible = state.Form == GovernmentForm.Democracy;
        Allow(_election, politics.CanCallElection, "Die Wahl kommt früher. Wer dann vorn liegt, regiert");
        ShowForm(politics);
    }

    private static void Allow(Button button, CommandResult result, string help)
    {
        button.Disabled = result != CommandResult.Accepted;
        button.TooltipText = button.Disabled ? Texts.Refusal(result) : help;
    }

    private void ShowState(PoliticsInfo politics)
    {
        var state = politics.State;
        var isDemocracy = state.Form == GovernmentForm.Democracy;
        var trend = politics.Goal > state.Satisfaction + 10 ? "steigt" : politics.Goal < state.Satisfaction - 10 ? "sinkt" : "bleibt so";
        _state.Show(
        [
            new(LineKind.Row, "Regierungsform", Texts.Form(state.Form)),
            new(LineKind.Row, "An der Macht", politics.Ruling.Name),
            new(LineKind.Row, "Nächste Wahl", state.NextElection is { } next ? Texts.Date(next) : isDemocracy ? "nach dem Krieg" : "keine freien Wahlen"),
            new(LineKind.Meter, $"Zufriedenheit ({trend})", $"{state.Satisfaction / 10} %", Texts.SatisfactionColor(state.Satisfaction), state.Satisfaction / 10),
            new(LineKind.Row, "Leistung der Fabriken dadurch", $"{Texts.Signed(politics.OutputPercent)} %",
                politics.OutputPercent < 0 ? Sheet.Bad : politics.OutputPercent > 0 ? Sheet.Good : Sheet.Muted),
            new(LineKind.Row, "Gefahr eines Umsturzes", politics.CoupChance == 0
                ? $"keine, solange die Zufriedenheit über {politics.CoupBelow / 10} % liegt"
                : $"{politics.CoupChance} % im Jahr", politics.CoupChance == 0 ? Sheet.Good : Sheet.Bad),
            new(LineKind.Section, "Was die Menschen bewegt"),
            .. politics.Reasons.Where(reason => reason.Points != 0).Select(reason => new SheetLine(
                LineKind.Row, Texts.Reason(reason.Kind), Texts.Points(reason.Points), reason.Points > 0 ? Sheet.Good : Sheet.Bad)),
        ]);
    }

    private void ShowForm(PoliticsInfo politics)
    {
        var isDemocracy = politics.State.Form == GovernmentForm.Democracy;
        var ownForm = politics.Ruling.Definition.Form;
        _newForm = !isDemocracy ? GovernmentForm.Democracy : ownForm == GovernmentForm.Democracy ? GovernmentForm.Authoritarian : ownForm;
        Allow(
            _form,
            isDemocracy ? politics.CanAbolish : politics.CanFree,
            isDemocracy ? "Das Parlament wird aufgelöst, und deine Regierung herrscht ohne Wahlen" : "Die Menschen dürfen wieder wählen. Deine Regierung kann dabei verlieren");
        _isSure &= !_form.Disabled;
        _form.Text = _isSure ? "Wirklich? Dann noch einmal klicken" : isDemocracy ? "Wahlen abschaffen" : "Freie Wahlen zulassen";
    }

    private void ChangeForm()
    {
        if (!_isSure)
        {
            _isSure = true;
            _form.Text = "Wirklich? Dann noch einmal klicken";
            return;
        }

        _isSure = false;
        _choose(player => new ChangeGovernmentForm(player, _newForm));
    }
}
