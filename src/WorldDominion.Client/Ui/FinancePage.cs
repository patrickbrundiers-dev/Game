using Godot;
using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Debts, interest and the economic crisis of the player's country, and where else there are crises.</summary>
internal sealed partial class FinancePage : VBoxContainer
{
    private static readonly (CrisisPolicy Policy, string Name, string Help)[] Policies =
    [
        (CrisisPolicy.None, "Abwarten", "Die Krise vergeht von selbst"),
        (CrisisPolicy.Stimulus, "Staatliche Bauprogramme", "Kosten 15 % der Steuern. Die Krise vergeht doppelt so schnell"),
        (CrisisPolicy.Savings, "Eiserner Sparkurs", "Bringt 10 % mehr Steuern. Die Krise dauert doppelt so lange"),
    ];

    /// <summary>One step of the buttons is this part of a year's output.</summary>
    private const int StepPercent = 5;
    private const int MostCrises = 5;

    private readonly Action<Func<CountryId, GameCommand>> _choose;
    private readonly List<Button> _policies = [];
    private readonly Sheet _debts;
    private readonly Sheet _crisis;
    private readonly Sheet _others;
    private readonly Button _borrow;
    private readonly Button _repay;
    private readonly Button _repayAll;
    private readonly Button _bankruptcy;
    private readonly CheckBox _automatic;
    private long _step;
    private long _repayStep;
    private long _repayMost;
    private bool _isSure;
    private (GameSession Session, EconomyInfo Economy)? _last;

    public FinancePage(float width, Action<Func<CountryId, GameCommand>> choose)
    {
        _choose = choose;
        AddThemeConstantOverride("separation", 8);
        AddChild(_debts = new Sheet(width));
        var loans = new HBoxContainer();
        AddChild(loans);
        _borrow = Texts.AddButton(loans, string.Empty, () => _choose(player => new Borrow(player, _step)), "Das Geld kommt sofort in die Kasse. Zinsen kosten jeden Tag Geld");
        _repay = Texts.AddButton(loans, string.Empty, () => _choose(player => new RepayDebt(player, _repayStep)));
        _repayAll = Texts.AddButton(loans, "So viel wie möglich tilgen", () => _choose(player => new RepayDebt(player, _repayMost)));
        _automatic = new CheckBox
        {
            Text = "Bei leerer Kasse selbst leihen, bei voller Kasse tilgen",
            FocusMode = FocusModeEnum.None,
        };
        Texts.Lighten(_automatic);
        _automatic.Pressed += () =>
        {
            var isAutomatic = _automatic.ButtonPressed;
            _choose(player => new SetAutomaticLoans(player, isAutomatic));
        };
        AddChild(_automatic);
        var bankruptcy = new HBoxContainer();
        AddChild(bankruptcy);
        _bankruptcy = Texts.AddButton(
            bankruptcy, string.Empty, DeclareBankruptcy, "Alle Schulden sind weg, aber es folgt eine schwere Krise, und fünf Jahre lang leiht dir niemand Geld");

        Sheet.AddSection(this, "Wirtschaftskrise");
        AddChild(_crisis = new Sheet(width));
        var policies = new HBoxContainer();
        AddChild(policies);
        foreach (var (policy, name, help) in Policies)
        {
            var button = Texts.AddButton(policies, name, () => _choose(player => new SetCrisisPolicy(player, policy)), help);
            button.ToggleMode = true;
            _policies.Add(button);
        }

        Sheet.AddSection(this, "Krisen in anderen Ländern");
        AddChild(_others = new Sheet(width));
        VisibilityChanged += () =>
        {
            _isSure = false;
            if (_last is { } last)
            {
                Refresh(last.Session, last.Economy);
            }
        };
    }

    /// <summary>Shows the current numbers.</summary>
    public void Refresh(GameSession session, EconomyInfo economy)
    {
        // Time may stand still when the player opens the page, so the numbers have to be at hand.
        _last = (session, economy);
        if (!IsVisibleInTree() || economy.Finance is not { } finance)
        {
            return;
        }

        var state = finance.State;
        _step = GetStep(finance);
        _repayMost = Math.Max(0, Math.Min(state.Debt, economy.Money));
        _repayStep = Math.Min(_step, _repayMost);
        ShowDebts(session, economy, finance);
        _borrow.Text = $"{Texts.Thousandths(_step)} leihen";
        _borrow.Disabled = _step == 0 || _step > finance.Credit;
        _repay.Text = $"{Texts.Thousandths(_step)} tilgen";
        _repay.Disabled = _repayStep < Math.Min(_step, state.Debt) || _repayStep == 0;
        _repayAll.Disabled = _repayMost == 0;
        _automatic.SetPressedNoSignal(state.BorrowsWhenShort);
        _isSure &= state.Debt > 0;
        _bankruptcy.Disabled = state.Debt == 0;
        _bankruptcy.Text = _isSure ? "Wirklich? Dann noch einmal klicken" : "Staatspleite erklären";

        ShowCrisis(finance);
        for (var i = 0; i < Policies.Length; i++)
        {
            var isChosen = state.Policy == Policies[i].Policy;
            _policies[i].SetPressedNoSignal(isChosen);
            _policies[i].MouseFilter = isChosen ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
            _policies[i].Disabled = state.Crisis == 0;
        }

        ShowOthers(session);
    }

    private void ShowDebts(GameSession session, EconomyInfo economy, FinanceInfo finance)
    {
        var state = finance.State;
        var isHeavy = finance.DebtPercent * 100 / finance.BankruptcyPercent;
        List<SheetLine> lines =
        [
            new(LineKind.Row, "Kasse", $"{Texts.Thousandths(economy.Money)}, am Tag {Texts.Signed((int)(economy.Budget.Balance / 1000))}"),
            new(
                LineKind.Row, "Schulden",
                state.Debt == 0 ? "keine" : $"{Texts.Thousandths(state.Debt)}, das sind {finance.DebtPercent} % einer Jahresleistung",
                isHeavy >= 70 ? Sheet.Bad : isHeavy >= 40 ? Sheet.Warning : Sheet.Good),
            new(LineKind.Row, "Zinsen", $"{(finance.Interest / 10.0).ToString("0.0", Texts.Numbers)} % im Jahr, {Texts.Work(finance.DailyInterest)} am Tag"),
            new(LineKind.Row, "Noch zu leihen", state.NoCreditUntil > session.CurrentTime
                ? $"nichts bis {Texts.Date(state.NoCreditUntil.Value)}, wegen der Staatspleite"
                : Texts.Thousandths(finance.Credit)),
        ];
        if (economy.Budget.Loans != 0)
        {
            lines.Add(new(LineKind.Row, economy.Budget.Loans > 0 ? "Gestern selbst geliehen" : "Gestern selbst getilgt", Texts.Work(Math.Abs(economy.Budget.Loans))));
        }

        lines.Add(new(
            LineKind.Text,
            $"Je höher die Schulden, desto höher die Zinsen. Ab {finance.BankruptcyPercent} % ist dein Land im Frieden pleite.",
            Color: Sheet.Muted));
        _debts.Show([.. lines]);
    }

    private void ShowCrisis(FinanceInfo finance)
    {
        var state = finance.State;
        _crisis.Show(state.Crisis == 0
            ? [new(LineKind.Text, "Deine Wirtschaft läuft gut. Hohe Schulden und Handelspartner in der Krise machen eine neue Krise wahrscheinlicher.", Color: Sheet.Muted)]
            :
            [
                new(LineKind.Row, "Verlust", $"{finance.LostPercent} % der Leistung aller Fabriken", Sheet.Bad),
                new(
                    LineKind.Row, "Aussicht",
                    state.CrisisPeak > state.Crisis ? $"wird schlimmer, vorbei in etwa {finance.MonthsLeft} Monaten" : $"wird besser, vorbei in etwa {finance.MonthsLeft} Monaten",
                    state.CrisisPeak > state.Crisis ? Sheet.Bad : Sheet.Good),
                new(LineKind.Row, "Kosten für Bauprogramme", $"{Texts.Work(finance.DailyStimulus)} am Tag"),
                new(LineKind.Row, "Mehr Einnahmen beim Sparen", $"{Texts.Work(finance.DailySavings)} am Tag"),
                new(LineKind.Text, "Aufrüstung hilft aus der Krise, weil der Staat dann mehr bestellt.", Color: Sheet.Muted),
            ]);
    }

    private void ShowOthers(GameSession session)
    {
        var all = session.CompareCountries();
        var ill = all.Where(country => country.CrisisLoss > 0 && country.Country != session.Player)
            .OrderByDescending(country => country.Industry * country.CrisisLoss).ToArray();
        _others.Show(ill.Length == 0
            ? [new(LineKind.Text, "Keine.", Color: Sheet.Muted)]
            :
            [
                .. ill.Take(MostCrises).Select(country => new SheetLine(
                    LineKind.Row, session.GetCountry(country.Country).Definition.Name, $"−{country.CrisisLoss} % Leistung", Sheet.Warning)),
                new(LineKind.Text, $"Insgesamt {ill.Length} von {all.Count} Ländern.", Color: Sheet.Muted),
            ]);
    }

    private void DeclareBankruptcy()
    {
        if (_isSure)
        {
            _choose(player => new DeclareBankruptcy(player));
        }

        _isSure = !_isSure;
    }

    /// <summary>A round number near the usual part of a year's output.</summary>
    private static long GetStep(FinanceInfo finance)
    {
        var wanted = finance.YearlyOutput * StepPercent / 100;
        var unit = 1000L;
        while (unit * 10 <= wanted)
        {
            unit *= 10;
        }

        return wanted / unit * unit;
    }
}
