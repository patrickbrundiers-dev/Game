using Godot;
using Microsoft.Extensions.Logging;
using WorldDominion.Application;
using WorldDominion.Application.Map;
using WorldDominion.Client.Map;
using WorldDominion.Client.Ui;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Persistence;

namespace WorldDominion.Client;

/// <summary>
/// Composition root of the game. It wires the modules together and connects the map with the panels.
/// Run with <c>-- --smoke-test</c> to quit after startup with exit code 0 (success) or 1 (failure).
/// </summary>
public partial class Main : Node
{
    private const string SmokeTestArgument = "--smoke-test";
    private const string ScenarioPath = "res://scenarios/world-1933.json";
    private const float PanelGap = 16;
    private const string QuickSaveName = "Schnellspeicherung";

    /// <summary>Everything less important about other countries is only in the newspaper.</summary>
    private const int LeastImportanceOfMessage = 70;

    private readonly HashSet<DivisionId> _selected = [];
    private ILoggerFactory? _loggerFactory;
    private ILogger _logger = null!;
    private SqliteSaveGameStore _saves = null!;
    private GameSession? _session;
    private bool _isRunning;
    private PlaceId? _place;
    private MapView _map = null!;
    private MapLabels _labels = null!;
    private UnitLayer _units = null!;
    private InfoPanel _info = null!;
    private TimeBar _timeBar = null!;
    private UnitPanel _unitPanel = null!;
    private CountryPanel _country = null!;
    private ResearchPanel _research = null!;
    private OfferPanel _offer = null!;
    private ConferencePanel _conference = null!;
    private ComparisonPanel _comparison = null!;
    private EventPanel _event = null!;
    private NewspaperPanel _newspaper = null!;
    private GameMenu _menu = null!;
    private NewsFeed _news = null!;
    private bool _isInDanger;

    public override void _Ready()
    {
        _loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(new GodotLoggerProvider()));
        _logger = _loggerFactory.CreateLogger<Main>();
        _map = GetNode<MapView>("Map");
        _labels = GetNode<MapLabels>("LabelLayer/Labels");
        _units = GetNode<UnitLayer>("LabelLayer/Units");
        _info = GetNode<InfoPanel>("Hud/Info");
        _timeBar = GetNode<TimeBar>("Hud/TopBar");
        _unitPanel = GetNode<UnitPanel>("Hud/Selection");
        _country = GetNode<CountryPanel>("Hud/Country");
        _research = GetNode<ResearchPanel>("Hud/Research");
        _offer = GetNode<OfferPanel>("Hud/Offer");
        _conference = GetNode<ConferencePanel>("Hud/Conference");
        _comparison = GetNode<ComparisonPanel>("Hud/Comparison");
        _event = GetNode<EventPanel>("Hud/Event");
        _newspaper = GetNode<NewspaperPanel>("Hud/Newspaper");
        _menu = GetNode<GameMenu>("Hud/Menu");
        _news = GetNode<NewsFeed>("Hud/News");
        GetNode<Minimap>("Hud/Minimap").Attach(_map);
        _saves = new SqliteSaveGameStore(
            ProjectSettings.GlobalizePath("user://saves"), _loggerFactory.CreateLogger<SqliteSaveGameStore>());
        var exitCode = 0;
        try
        {
            ShowSession(StartSession(_loggerFactory));
            _map.Camera.ShowArea(Area(-12, 72, 45, 34));
            ConnectControls();
            OpenMenu();
            if (OS.GetCmdlineUserArgs().Contains(SmokeTestArgument))
            {
                RunSmokeTest();
            }
        }
#pragma warning disable CA1031 // Last line of defence: the player must see the error.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogStartFailed(_logger, exception);
            var error = GetNode<Label>("Hud/Error");
            error.Text = $"Start fehlgeschlagen:\n{exception.Message}";
            error.Show();
            _menu.Hide();
            SetProcess(false);
            exitCode = 1;
        }

        if (OS.GetCmdlineUserArgs().Contains(SmokeTestArgument))
        {
            GetTree().Quit(exitCode);
        }
    }

    public override void _Process(double delta)
    {
        if (_session is null || _menu.Visible || _session.Update(TimeSpan.FromSeconds(delta)) == 0)
        {
            return;
        }

        ReportEvents(_session);
        RefreshGame();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key || !_isRunning)
        {
            return;
        }

        if (key.Keycode == Key.Escape)
        {
            if (_newspaper.Visible)
            {
                _newspaper.Hide();
                return;
            }

            if (_research.Visible)
            {
                _research.Hide();
                return;
            }

            if (_comparison.Visible)
            {
                _comparison.Hide();
                return;
            }

            ToggleMenu();
        }
        else if (_menu.Visible)
        {
            return;
        }
        else if (key.Keycode == Key.Space)
        {
            TogglePause();
        }
        else if (key.Keycode is >= Key.Key1 and < Key.Key1 + 5)
        {
            SetSpeed((int)(key.Keycode - Key.Key1) + 1);
        }
        else if (key.Keycode == Key.P)
        {
            ToggleCountryPanel();
        }
        else if (key.Keycode == Key.F)
        {
            ToggleResearch();
        }
        else if (key.Keycode == Key.L)
        {
            ToggleComparison();
        }
        else if (key.Keycode == Key.Z)
        {
            ToggleNewspaper();
        }
        else if (key.Keycode == Key.F5)
        {
            Save(QuickSaveName);
        }
        else if (key.Keycode == Key.F9)
        {
            Load(QuickSaveName);
        }
    }

    public override void _ExitTree() => _loggerFactory?.Dispose();

    private static GameSession StartSession(ILoggerFactory loggers)
    {
        var databasePath = ProjectSettings.GlobalizePath("user://world-dominion.db");
        var bootstrapper = new GameBootstrapper(
            new SqliteDatabaseInitializer(databasePath, loggers.CreateLogger<SqliteDatabaseInitializer>()),
            new SqliteWorldDataStore(databasePath, loggers.CreateLogger<SqliteWorldDataStore>()),
            loggers.CreateLogger<GameBootstrapper>());
        var bytes = Godot.FileAccess.GetFileAsBytes(ScenarioPath);
        if (bytes.Length == 0)
        {
            throw new FileNotFoundException($"{ScenarioPath}: {Godot.FileAccess.GetOpenError()}");
        }

        using var scenario = new MemoryStream(bytes);
        return bootstrapper.Start(scenario);
    }

    private static Rect2 Area(double west, double north, double east, double south)
    {
        var (left, top) = MapProjection.Project(west, north);
        var (right, bottom) = MapProjection.Project(east, south);
        return new Rect2((float)left, (float)top, (float)(right - left), (float)(bottom - top));
    }

    private void ConnectControls()
    {
        _map.Clicked += OnMapClicked;
        _timeBar.PauseToggled += TogglePause;
        _timeBar.SpeedChosen += SetSpeed;
        _timeBar.MenuOpened += ToggleMenu;
        _timeBar.CountryToggled += ToggleCountryPanel;
        _timeBar.ResearchToggled += ToggleResearch;
        _timeBar.ComparisonToggled += ToggleComparison;
        _timeBar.NewspaperToggled += ToggleNewspaper;
        _event.Decided += Execute;
        _comparison.CountryChosen += ShowCountry;
        _conference.DraftChanged += _map.ShowDraft;
        _conference.Decided += Execute;
        _research.CommandChosen += createCommand => Execute(createCommand(_session!.Player));
        _country.CommandChosen += createCommand => Execute(createCommand(_session!.Player));
        _country.ArmyGroupChosen += group => SelectOwn(division => division.ArmyGroup == group);
        _country.FreeDivisionsChosen += () => SelectOwn(division => division.ArmyGroup is null && division.Type.IsLand);
        _info.ActionChosen += Execute;
        _offer.WishAnswered += (wish, accept) => Execute(new AnswerWish(wish.To, wish.From, wish.Kind, accept));
        _offer.Answered += (offer, accept) => Execute(new AnswerOffer(offer.To, offer.From, offer.Kind, accept));
        _unitPanel.GroupRequested += FormGroup;
        _unitPanel.GroupDissolved += group => Execute(new AssignToArmyGroup(
            _session!.Player, null, [.. _session.Divisions.Where(division => division.ArmyGroup == group).Select(division => division.Id)]));
        _unitPanel.GroupOrdered += (group, order, target) =>
            Execute(new SetArmyGroupOrder(_session!.Player, group, order, target));
        _unitPanel.StopPressed += () => Order(division => new StopDivision(_session!.Player, division));
        _unitPanel.KindChosen += symbol =>
        {
            _selected.IntersectWith(_session!.Divisions.Where(division => division.Type.Symbol == symbol).Select(division => division.Id));
            RefreshGame();
        };
        _unitPanel.MissionChosen += mission => Order(division => new SetAirMission(_session!.Player, division, mission));
        _menu.CountryChosen += country =>
        {
            BeginGame(_session!.StartNew(country));
            ShowCapital(_session.GetCountry(country).Definition);
        };
        _menu.SaveRequested += Save;
        _menu.LoadRequested += Load;
        _menu.QuitRequested += () => GetTree().Quit();
    }

    private void ShowSession(GameSession session)
    {
        _session = session;
        _selected.Clear();
        _map.ShowSession(session);
        _labels.ShowSession(session, _map.Camera);
        _units.ShowSession(session, _map.Camera, _labels.Anchors);
        _news.Clear();
        SelectPlace(null);
        RefreshGame();
    }

    private void BeginGame(GameSession session)
    {
        ShowSession(session);
        _isRunning = true;
        _menu.Hide();
        _newspaper.Hide();
    }

    private void RefreshGame()
    {
        DivisionInfo[] selected = [.. _session!.Divisions.Where(division => _selected.Contains(division.Id))];
        _selected.IntersectWith(selected.Select(division => division.Id));
        _units.Refresh(_selected);
        _timeBar.Refresh(_session!);
        _unitPanel.Refresh(_session!, selected);
        _country.Refresh(_session!);
        _research.Refresh(_session!);
        PlaceUnitPanel();
        _comparison.Refresh(_session!);
        _conference.Refresh(_session!);
        _event.Refresh(_session!);
        _offer.Refresh(_session!);
        _offer.Visible &= !_conference.Visible;
        _map.RefreshSeas();
        WarnOfCoup(_session!);
        if (_place?.Province is { } province)
        {
            _info.ShowProvince(_session!, province);
        }
        else if (_place?.Zone is { } zone)
        {
            _info.ShowSeaZone(_session!, zone);
        }
    }

    /// <summary>Tells the player once when the government could be overthrown from now on.</summary>
    private void WarnOfCoup(GameSession session)
    {
        var chance = session.GetCountry(session.Player).Politics?.CoupChance ?? 0;
        if (chance > 0 && !_isInDanger)
        {
            ShowMessage($"Deiner Regierung droht ein Umsturz ({chance} % im Jahr). Was hilft, steht unter „Wirtschaft und Heer“ auf der Seite „Innenpolitik“.", NewsTone.Bad);
        }

        _isInDanger = chance > 0;
    }

    /// <summary>Tells the player what happened and redraws the map where provinces changed hands.</summary>
    private void ReportEvents(GameSession session)
    {
        string Country(CountryId id) => session.GetCountry(id).Definition.Name;
        string Province(ProvinceId id) => session.GetProvince(id).Definition.Name;
        string Party(CountryId country, PartyId party) =>
            session.GetCountry(country).Politics?.Parties.FirstOrDefault(entry => entry.Definition.Id == party)?.Name ?? party.Value;
        string Technology(TechnologyId id) => session.Technologies.First(technology => technology.Id == id).Name;
        string NewTypes(TechnologyId id) =>
            string.Concat(session.UnitTypes.Where(type => type.Requires == id).Select(type => $" Neue Truppe: {type.Name}."));
        var (hasNewControllers, hasNewOwners, hasSurrendered) = (false, false, false);
        foreach (var happened in session.TakeEvents())
        {
            switch (happened)
            {
                case WarDeclared war:
                    LogWarDeclared(_logger, war.Time, war.Attacker, war.Defender, war.AttackerPower, war.DefenderPower);
                    ShowMessage($"{Country(war.Attacker)} erklärt {Country(war.Defender)} den Krieg "
                        + $"(Kampfkraft {war.AttackerPower} gegen {war.DefenderPower})."
                        + (war.Reason is { } reason ? $" Grund: {Texts.Reason(reason)}." : " Ziel: Eroberung."), NewsTone.Bad);
                    if (war.Defender == session.Player)
                    {
                        session.Clock.SetPaused(true);
                    }

                    break;
                case WarJoined joined:
                    LogWarJoined(_logger, joined.Time, joined.Country, joined.Supported, joined.Enemy);
                    ShowMessage($"{Country(joined.Country)} tritt für {Country(joined.Supported)} in den Krieg gegen {Country(joined.Enemy)} ein.", NewsTone.Bad);
                    if (joined.Country == session.Player || joined.Enemy == session.Player)
                    {
                        session.Clock.SetPaused(true);
                    }

                    break;
                case PeaceMade peace:
                    LogPeaceMade(_logger, peace.Time, peace.First, peace.Second, peace.Terms);
                    (hasNewControllers, hasNewOwners) = (true, true);
                    ShowMessage($"{Country(peace.First)} und {Country(peace.Second)} schließen Frieden.", NewsTone.Good);
                    break;
                case TreatySigned { Treaty: var treaty }:
                    ShowMessage(treaty.Kind switch
                    {
                        TreatyKind.Alliance => $"{Country(treaty.First)} und {Country(treaty.Second)} sind jetzt verbündet.",
                        TreatyKind.Guarantee => $"{Country(treaty.First)} garantiert die Unabhängigkeit von {Country(treaty.Second)}.",
                        _ => $"{Country(treaty.First)} und {Country(treaty.Second)} schließen einen Nichtangriffspakt.",
                    });
                    break;
                case TreatyCancelled cancelled when cancelled.By == session.Player || cancelled.Partner == session.Player:
                    ShowMessage($"{Country(cancelled.By)} kündigt einen Vertrag mit {Country(cancelled.Partner)}.");
                    break;
                case TreatyExpired { Treaty: var treaty } when treaty.First == session.Player || treaty.Second == session.Player:
                    ShowMessage($"Ein Vertrag zwischen {Country(treaty.First)} und {Country(treaty.Second)} läuft aus.");
                    break;
                case OfferMade { Offer: var offer } when offer.To == session.Player:
                    session.Clock.SetPaused(true);
                    break;
                case OfferMade { Offer: var offer } when offer.From == session.Player:
                    ShowMessage($"{Country(offer.To)} prüft dein Angebot.");
                    break;
                case OfferDeclined { Offer: var offer } when offer.From == session.Player:
                    ShowMessage($"{Country(offer.To)} lehnt dein Angebot ab.");
                    break;
                case WishMade { Wish: var wish } when wish.To == session.Player:
                    session.Clock.SetPaused(true);
                    break;
                case WishMade or WishAnswered or LandingNear or WishEnded:
                    if (WishTexts.Describe(session, happened) is { } agreement)
                    {
                        ShowMessage(agreement.Text, agreement.Tone);
                    }

                    break;
                case ProvinceTransferred transfer:
                    hasNewOwners = true;
                    ShowMessage($"{Province(transfer.Province)} gehört jetzt zu {Country(transfer.To)}.");
                    break;
                case CountrySurrendered surrender:
                    LogSurrendered(_logger, surrender.Time, surrender.Country, surrender.Victor);
                    hasNewOwners = true;
                    ShowMessage($"{Country(surrender.Country)} kapituliert vor {Country(surrender.Victor)}.", NewsTone.Bad);
                    hasSurrendered |= surrender.Country == session.Player;
                    break;
                case EventOccurred { Event: var open } when open.Country == session.Player:
                    session.Clock.SetPaused(true);
                    break;
                case EventDecided decided when decided.Importance >= LeastImportanceOfMessage || decided.Event.Partner == session.Player:
                    var item = NewsTexts.Write(session, new NewsItem(
                        decided.Time, NewsKind.Event, decided.Importance, decided.Event.Country, decided.Event.Partner, decided.Event.Event.Value, decided.Choice, decided.Event.Province));
                    ShowMessage($"{item.Headline}.");
                    break;
                case ConferenceOpened conference when conference.Victor == session.Player:
                    session.Clock.SetPaused(true);
                    break;
                case PeaceSettled settled:
                    LogPeaceSettled(_logger, settled.Time, settled.Loser, settled.Victor, settled.GivenAway, settled.ReparationPercent);
                    hasNewOwners = true;
                    if (settled.IsLoserAlive)
                    {
                        ShowMessage($"{Country(settled.Loser)} besteht nach dem Frieden mit {Country(settled.Victor)} weiter."
                            + (settled.ReparationPercent > 0 ? $" Das Land zahlt zehn Jahre lang {settled.ReparationPercent} % seiner Steuern." : string.Empty)
                            + (settled.IsDisarmed ? " Es muss abrüsten und darf keinen Krieg beginnen." : string.Empty));
                    }

                    break;
                case CountryLiberated liberated:
                    hasNewOwners = true;
                    ShowMessage($"{Country(liberated.Country)} ist befreit und wieder unabhängig, dank {Country(liberated.By)}.", NewsTone.Good);
                    break;
                case CountryFounded founded:
                    LogFounded(_logger, founded.Time, founded.Country, founded.From, founded.IsReleased);
                    hasNewOwners = true;
                    ShowMessage(
                        founded.IsReleased
                            ? $"Ein neuer Staat entsteht: {Country(founded.Country)}. Bisher gehörte das Land zu {Country(founded.From)}."
                            : $"{Country(founded.Country)} macht sich unabhängig. Bisher herrschte dort {Country(founded.From)}.",
                        founded.From == session.Player && !founded.IsReleased ? NewsTone.Bad : NewsTone.Good);
                    break;
                case IndependenceDemanded demand when demand.Ruler == session.Player:
                    ShowMessage($"In deiner Kolonie fordern die Menschen einen eigenen Staat: {Country(demand.Country)}. Was du tun kannst, steht unter „Wirtschaft und Heer“ auf der Seite „Reich“.", NewsTone.Bad);
                    break;
                case SupportRevealed revealed when revealed.Supporter == session.Player:
                    ShowMessage($"{Country(revealed.Against)} weiß jetzt, dass du {Country(revealed.Recipient)} hilfst.", NewsTone.Bad);
                    break;
                case SupportRevealed revealed when revealed.Against == session.Player || revealed.Recipient == session.Player:
                    ShowMessage($"{Country(revealed.Supporter)} hilft {Country(revealed.Recipient)} gegen {Country(revealed.Against)}.", revealed.Against == session.Player ? NewsTone.Bad : NewsTone.Good);
                    break;
                case SupportEscalated escalated when escalated.Supporter == session.Player:
                    ShowMessage($"{Country(escalated.Against)} hat genug von deiner Hilfe für {Country(escalated.Recipient)}. Kein Vertrag schützt dich mehr vor einem Angriff.", NewsTone.Bad);
                    session.Clock.SetPaused(true);
                    break;
                case SupportEscalated escalated when escalated.Against == session.Player:
                    ShowMessage($"{Country(escalated.Supporter)} hilft {Country(escalated.Recipient)} seit langer Zeit gegen dich. Alle Nichtangriffspakte zwischen euch sind hinfällig.", NewsTone.Bad);
                    break;
                case SupportEnded { Support: var support } ended when support.Supporter == session.Player:
                    ShowMessage($"Deine Hilfe für {Country(support.Recipient)} ist zu Ende."
                        + (ended.Volunteers == 0 ? string.Empty : $" Heimgekehrte Verbände: {ended.Volunteers}."));
                    break;
                case NuclearPowerEmerged power:
                    ShowMessage(
                        power.Country == session.Player ? "Dein Land hat seinen ersten Atomsprengkopf." : $"{Country(power.Country)} hat jetzt Atomwaffen.",
                        power.Country == session.Player ? NewsTone.Good : NewsTone.Bad);
                    break;
                case NuclearStrike strike:
                    LogNuclearStrike(_logger, strike.Time, strike.By, strike.Against, strike.Arrived, strike.Launched, strike.Dead);
                    ShowMessage(DescribeStrike(session, strike), NewsTone.Bad);
                    if (strike.Against == session.Player)
                    {
                        session.Clock.SetPaused(true);
                    }

                    break;
                case NuclearWinterBegan:
                    ShowMessage("Ruß verdunkelt den Himmel über der ganzen Welt. Ernten fallen aus, und Fabriken stehen still.", NewsTone.Bad);
                    break;
                case DependencyBegan { Dependency: var bond }:
                    ShowMessage($"{Country(bond.Subject)} ist jetzt abhängig von {Country(bond.Overlord)}.", bond.Subject == session.Player ? NewsTone.Bad : NewsTone.Neutral);
                    break;
                case DependencyEnded { Dependency: var bond }:
                    ShowMessage($"{Country(bond.Subject)} ist nicht mehr abhängig von {Country(bond.Overlord)}.",
                        bond.Overlord == session.Player ? NewsTone.Neutral : NewsTone.Good);
                    break;
                case PeaceDutyEnded { Duty: var duty } when duty.Country == session.Player || duty.To == session.Player:
                    ShowMessage($"Die Pflichten von {Country(duty.Country)} aus dem Friedensvertrag mit {Country(duty.To)} enden.");
                    break;
                case CountryRestored restored:
                    LogRestored(_logger, restored.Time, restored.Country, restored.From);
                    hasNewOwners = true;
                    ShowMessage($"{Country(restored.Country)} ist wieder unabhängig. Bisher herrschte dort {Country(restored.From)}.",
                        restored.From == session.Player ? NewsTone.Bad : NewsTone.Good);
                    if (restored.Country == session.Player)
                    {
                        session.Clock.SetPaused(true);
                    }

                    break;
                case ProvinceCaptured capture:
                    hasNewControllers = true;
                    if (capture.By == session.Player)
                    {
                        ShowMessage($"{Province(capture.Province)} erobert.", NewsTone.Good);
                    }
                    else if (capture.From == session.Player)
                    {
                        ShowMessage($"{Province(capture.Province)} ist an {Country(capture.By)} verloren.", NewsTone.Bad);
                    }

                    break;
                case DivisionDestroyed loss when loss.Owner == session.Player:
                    ShowMessage($"{loss.Name} wurde vernichtet ({session.GetName(loss.Place)}).", NewsTone.Bad);
                    break;
                case DivisionFormed formed when FindOwn(formed.Division) is { } division:
                    ShowMessage($"{division.Name} steht bereit ({session.GetName(formed.Place)}).", NewsTone.Good);
                    break;
                case FactoriesBombed bombed when bombed.By == session.Player:
                    ShowMessage($"Unsere Bomben legen in {Province(bombed.Province)} {bombed.Percent} % der Fabriken still.", NewsTone.Good);
                    break;
                case FactoriesBombed bombed when session.GetProvince(bombed.Province).Controller == session.Player:
                    ShowMessage($"{Country(bombed.By)} bombardiert {Province(bombed.Province)}. {bombed.Percent} % der Fabriken stehen still.", NewsTone.Bad);
                    break;
                case FactoryBuilt built when built.Country == session.Player:
                    ShowMessage($"In {Province(built.Province)} arbeitet eine neue Fabrik.", NewsTone.Good);
                    break;
                case FortificationBuilt built when built.Country == session.Player:
                    ShowMessage($"Die Festung in {Province(built.Province)} hat jetzt Stufe {built.Level}.", NewsTone.Good);
                    break;
                case TechnologyLearned learned when learned.Country == session.Player:
                    ShowMessage($"Forschung abgeschlossen: {Technology(learned.Technology)}.{NewTypes(learned.Technology)}", NewsTone.Good);
                    break;
                case TechnologyLearned { IsFirst: true } learned:
                    ShowMessage($"Neu in der Welt: {Technology(learned.Technology)}, zuerst entwickelt von: {Country(learned.Country)}.");
                    break;
                case DivisionModernised modernised when FindOwn(modernised.Division) is { } division:
                    ShowMessage($"{division.Name} hat neue Ausrüstung: {division.Type.Name}.", NewsTone.Good);
                    break;
                case CrisisBegan crisis:
                    ShowMessage(
                        crisis.From is { } source
                            ? $"Die Wirtschaftskrise greift von {Country(source)} auf {Country(crisis.Country)} über."
                            : $"{Country(crisis.Country)}: Eine Wirtschaftskrise beginnt.",
                        crisis.Country == session.Player ? NewsTone.Bad : NewsTone.Neutral);
                    break;
                case CrisisEnded recovery when recovery.Country == session.Player:
                    ShowMessage("Die Wirtschaftskrise ist überwunden. Die Fabriken arbeiten wieder mit voller Kraft.", NewsTone.Good);
                    break;
                case CountryBankrupt bankruptcy:
                    ShowMessage($"{Country(bankruptcy.Country)} ist pleite und zahlt seine Schulden nicht mehr.", bankruptcy.Country == session.Player ? NewsTone.Bad : NewsTone.Neutral);
                    break;
                case ElectionHeld election when election.Country == session.Player:
                    ShowMessage(
                        election.Winner == election.Previous
                            ? $"Die Wahl ist gewonnen: {election.Percent} % für „{Party(election.Country, election.Winner)}“."
                            : $"Die Regierung ist abgewählt. „{Party(election.Country, election.Winner)}“ gewinnt mit {election.Percent} %.");
                    break;
                case GovernmentOverthrown coup:
                    ShowMessage(
                        $"{Country(coup.Country)}: Umsturz! An der Macht ist jetzt „{Party(coup.Country, coup.By)}“.",
                        coup.Country == session.Player ? NewsTone.Bad : NewsTone.Neutral);
                    break;
                case GovernmentFormChanged change:
                    ShowMessage($"{Country(change.Country)} ändert die Regierungsform: {Texts.Form(change.Form)}.");
                    break;
                case WarEconomyEnded ended when ended.Country == session.Player:
                    ShowMessage("Der Krieg ist vorbei. Die Kriegswirtschaft endet.");
                    break;
                case AttackFailed failed when FindOwn(failed.Division) is { } division:
                    ShowMessage($"{division.Name} bricht den Angriff auf {Province(failed.Province)} ab.");
                    break;
                case DivisionRetreated retreat when FindOwn(retreat.Division) is { } division:
                    ShowMessage($"{division.Name} zieht sich zurück ({session.GetName(retreat.From)}).", NewsTone.Bad);
                    break;
                case DivisionArrived arrival when FindOwn(arrival.Division) is { ArmyGroup: null } division:
                    ShowMessage($"{division.Name} ist angekommen ({session.GetName(arrival.Place)}).");
                    break;
            }
        }

        if (hasNewControllers || hasNewOwners)
        {
            _map.Refresh();
        }

        if (hasNewOwners)
        {
            _labels.Refresh(session);
        }

        if (hasSurrendered)
        {
            session.Clock.SetPaused(true);
            if (session.GetCountry(session.Player).ProvinceCount == 0)
            {
                OpenMenu("Dein Land hat kapituliert. Du kannst weiter zusehen oder ein neues Spiel beginnen.");
            }
        }

        DivisionInfo? FindOwn(DivisionId id) =>
            session.Divisions.FirstOrDefault(division => division.Id == id && division.Owner == session.Player);
    }

    private void OnMapClicked(MapClick click)
    {
        if (_menu.Visible)
        {
            return;
        }

        if (click.IsOrder)
        {
            if (click.Place is { } target)
            {
                Order(division => new MoveDivision(_session!.Player, division, target));
            }

            return;
        }

        // During a peace conference a click on one of its provinces gives it to the chosen country.
        if (click.Place?.Province is { } province && _conference.TryAssign(province))
        {
            return;
        }

        var divisions = _units.FindAt(click.Position);
        if (!click.Extends)
        {
            _selected.Clear();
        }

        // Foreign divisions can be looked at, but not gathered with others.
        if (divisions.Count > 0 && (!click.Extends || divisions[0].Owner == _session!.Player))
        {
            _selected.UnionWith(divisions.Select(division => division.Id));
        }

        SelectPlace(divisions.Count > 0 ? null : click.Place);
        RefreshGame();
    }

    /// <summary>Gives the same order to all selected divisions and reports the first refusal.</summary>
    private void Order(Func<DivisionId, GameCommand> createCommand)
    {
        var results = _selected.Order().Select(division => _session!.Execute(createCommand(division))).ToArray();
        var refusal = results.FirstOrDefault(result => result != CommandResult.Accepted);
        if (refusal != CommandResult.Accepted)
        {
            ShowMessage(Texts.Refusal(refusal), NewsTone.Bad);
        }

        RefreshGame();
    }

    private static string DescribeStrike(GameSession session, NuclearStrike strike)
    {
        var (by, against) = (session.GetCountry(strike.By).Definition.Name, session.GetCountry(strike.Against).Definition.Name);
        var places = Texts.Names(strike.Provinces.Select(province => session.GetProvince(province).Definition.Name), 3);
        return $"{(strike.IsRetaliation ? "Atomarer Gegenschlag" : "Atomschlag")} von {by} gegen {against}: {places}. "
            + (strike.Arrived == 0 ? "Kein Sprengkopf kam durch." : $"Rund {Texts.People(strike.Dead)} Menschen sind tot.");
    }

    private void Execute(GameCommand command)
    {
        var result = _session!.Execute(command);
        if (result != CommandResult.Accepted)
        {
            ShowMessage(Texts.Refusal(result), NewsTone.Bad);
        }

        ReportEvents(_session);
        RefreshGame();
    }

    private void FormGroup()
    {
        var own = _session!.Divisions.Where(division => _selected.Contains(division.Id) && division.Owner == _session.Player);
        Execute(new CreateArmyGroup(_session.Player, [.. own.Select(division => division.Id)]));
    }

    private void SelectOwn(Func<DivisionInfo, bool> filter)
    {
        _selected.Clear();
        _selected.UnionWith(_session!.Divisions
            .Where(division => division.Owner == _session.Player && filter(division))
            .Select(division => division.Id));
        RefreshGame();
    }

    private void ToggleCountryPanel()
    {
        if (!_menu.Visible)
        {
            _country.Visible = !_country.Visible;
            SelectPlace(null);
            RefreshGame();
        }
    }

    private void ToggleResearch()
    {
        if (_menu.Visible)
        {
            return;
        }

        if (_research.Visible)
        {
            _research.Hide();
        }
        else
        {
            _research.Open(_session!);
        }
    }

    private void ToggleNewspaper()
    {
        if (_newspaper.Visible)
        {
            _newspaper.Hide();
        }
        else if (_isRunning)
        {
            _newspaper.Open(_session!);
        }
    }

    private void ToggleComparison()
    {
        if (_menu.Visible)
        {
            return;
        }

        _comparison.Visible = !_comparison.Visible;
        _comparison.Refresh(_session!);
    }

    /// <summary>Moves the map to a country and shows what is known about its capital.</summary>
    private void ShowCountry(CountryId id)
    {
        _comparison.Hide();
        var definition = _session!.GetCountry(id).Definition;
        ShowCapital(definition);
        SelectPlace(definition.CapitalProvince);
        RefreshGame();
    }

    private void ShowCapital(CountryDefinition country) => _map.Camera.ShowArea(Area(
        country.Capital.Longitude - 11, country.Capital.Latitude + 5, country.Capital.Longitude + 11, country.Capital.Latitude - 5));

    private void TogglePause()
    {
        if (_isRunning && !_menu.Visible)
        {
            _session!.Clock.SetPaused(!_session.Clock.IsPaused);
            _timeBar.Refresh(_session);
        }
    }

    private void SetSpeed(int speed)
    {
        _session!.Clock.SetSpeed(speed);
        _timeBar.Refresh(_session);
    }

    private void ToggleMenu()
    {
        if (!_menu.Visible)
        {
            OpenMenu();
        }
        else if (_isRunning)
        {
            _menu.Hide();
        }
    }

    private void OpenMenu(string message = "") =>
        _menu.Open(_session!.Countries.Where(country => country.Playable), _saves.List(), _isRunning, message);

    private void Save(string name)
    {
        if (!SaveGameName.IsValid(name))
        {
            OpenMenu("Bitte einen Namen aus Buchstaben, Ziffern und Leerzeichen eingeben.");
            return;
        }

        try
        {
            _saves.Save(name, _session!.CreateSnapshot());
            _menu.Hide();
            ShowMessage($"Gespeichert als „{name}“.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            LogSaveFailed(_logger, exception);
            OpenMenu($"Speichern fehlgeschlagen: {exception.Message}");
        }
    }

    private void Load(string name)
    {
        try
        {
            BeginGame(_session!.Continue(_saves.Load(name)));
            ShowMessage($"„{name}“ geladen.");
        }
        catch (ForeignScenarioException exception)
        {
            LogLoadFailed(_logger, exception);
            OpenMenu("Dieser Spielstand stammt aus einem Szenario mit anderem Startdatum. Er lässt sich hier nicht fortsetzen.");
        }
        catch (Exception exception) when (exception is SaveGameException or IOException or UnauthorizedAccessException)
        {
            LogLoadFailed(_logger, exception);
            OpenMenu($"Laden fehlgeschlagen: {exception.Message}");
        }
    }

    private void ShowMessage(string text, NewsTone tone = NewsTone.Neutral) => _news.Add(text, tone);

    /// <summary>The panel of the selected units makes room for the panel of the country.</summary>
    private void PlaceUnitPanel() =>
        _unitPanel.OffsetLeft = _unitPanel.OffsetRight = _country.Visible ? _country.Position.X + _country.Size.X + PanelGap : PanelGap;

    /// <summary>The panels of a place and of the player's country share their place, so only one is open.</summary>
    private void SelectPlace(PlaceId? place)
    {
        _place = place;
        _map.Select(place);
        _info.Visible = place is not null;
        _country.Visible &= place is null;
    }

    /// <summary>Plays two days, saves and loads. This proves that the exported game can write and read its files.</summary>
    private void RunSmokeTest()
    {
        const string Name = "smoke-test";
        BeginGame(_session!.StartNew(_session.Countries.First(country => country.Playable).Id));
        _session.Clock.SetPaused(false);
        for (var i = 0; i < 48; i++)
        {
            _session.Update(TimeSpan.FromSeconds(0.2));
        }

        // Take part in a war as well, so that all rules have run once in the exported game.
        var neighbour = _session.GetNeighbours(_session.Player)[0];
        Execute(new DeclareWar(_session.Player, neighbour));
        Execute(new ProduceDivision(_session.Player, _session.UnitTypes.First(type => _session.CanRaise(type.Id)).Id));
        Execute(new SetEconomyMode(_session.Player, EconomyMode.War));
        Execute(new SetSpending(_session.Player, 20, 20));
        Execute(new QueueResearch(_session.Player, _session.Technologies[^1].Id));
        Execute(new BuildFactory(_session.Player, _session.GetCountry(_session.Player).Definition.CapitalProvince));
        var ship = _session.Divisions.First(division => division.Owner == _session.Player && division.Type.IsNaval);
        Execute(new MoveDivision(_session.Player, ship.Id, _session.GetSeaZone(ship.Location.Zone!.Value).Definition.Links[0]));
        var wing = _session.Divisions.First(division => division.Owner == _session.Player && division.Type.IsAir);
        Execute(new SetAirMission(_session.Player, wing.Id, AirMission.Bombing));
        ToggleComparison();
        ToggleComparison();
        _session.Clock.SetPaused(false);
        _session.Update(TimeSpan.FromSeconds(8));

        // Play until the first newspaper is out.
        _session.Clock.SetSpeed(GameClock.SpeedCount);
        for (var i = 0; i < 40 && Newspaper.CountIssues(GameTime.Start, _session.CurrentTime) == 0; i++)
        {
            _session.Update(TimeSpan.FromSeconds(1));
        }

        ReportEvents(_session);
        RefreshGame();
        ToggleNewspaper();
        ToggleNewspaper();
        var time = _session.CurrentTime;
        _saves.Save(Name, _session.CreateSnapshot());
        BeginGame(_session.Continue(_saves.Load(Name)));
        if (time == GameTime.Start || _session.CurrentTime != time || !_session.IsAtWar(_session.Player, neighbour))
        {
            throw new InvalidOperationException($"The loaded game shows {_session.CurrentTime} instead of {time}.");
        }
    }

    [LoggerMessage(EventId = 3000, Level = LogLevel.Critical, Message = "The client could not start.")]
    private static partial void LogStartFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 3003, Level = LogLevel.Information,
        Message = "War declared. Time={Time} Attacker={Attacker} Defender={Defender} AttackerPower={AttackerPower} DefenderPower={DefenderPower}")]
    private static partial void LogWarDeclared(
        ILogger logger, GameTime time, CountryId attacker, CountryId defender, long attackerPower, long defenderPower);

    [LoggerMessage(EventId = 3004, Level = LogLevel.Information,
        Message = "Country surrendered. Time={Time} Country={Country} Victor={Victor}")]
    private static partial void LogSurrendered(ILogger logger, GameTime time, CountryId country, CountryId victor);

    [LoggerMessage(EventId = 3005, Level = LogLevel.Information,
        Message = "War joined. Time={Time} Country={Country} Supported={Supported} Enemy={Enemy}")]
    private static partial void LogWarJoined(ILogger logger, GameTime time, CountryId country, CountryId supported, CountryId enemy);

    [LoggerMessage(EventId = 3006, Level = LogLevel.Information,
        Message = "Peace made. Time={Time} First={First} Second={Second} Terms={Terms}")]
    private static partial void LogPeaceMade(ILogger logger, GameTime time, CountryId first, CountryId second, OfferKind terms);

    [LoggerMessage(EventId = 3008, Level = LogLevel.Information,
        Message = "Peace settled. Time={Time} Loser={Loser} Victor={Victor} GivenAway={GivenAway} ReparationPercent={ReparationPercent}")]
    private static partial void LogPeaceSettled(
        ILogger logger, GameTime time, CountryId loser, CountryId victor, int givenAway, int reparationPercent);

    [LoggerMessage(EventId = 3007, Level = LogLevel.Information,
        Message = "Country restored. Time={Time} Country={Country} From={From}")]
    private static partial void LogRestored(ILogger logger, GameTime time, CountryId country, CountryId from);

    [LoggerMessage(EventId = 3009, Level = LogLevel.Information,
        Message = "Country founded. Time={Time} Country={Country} From={From} Released={IsReleased}")]
    private static partial void LogFounded(ILogger logger, GameTime time, CountryId country, CountryId from, bool isReleased);

    [LoggerMessage(EventId = 3010, Level = LogLevel.Warning,
        Message = "Nuclear strike. Time={Time} By={By} Against={Against} Arrived={Arrived} Launched={Launched} Dead={Dead}")]
    private static partial void LogNuclearStrike(ILogger logger, GameTime time, CountryId by, CountryId against, int arrived, int launched, long dead);

    [LoggerMessage(EventId = 3001, Level = LogLevel.Error, Message = "Saving failed.")]
    private static partial void LogSaveFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 3002, Level = LogLevel.Error, Message = "Loading failed.")]
    private static partial void LogLoadFailed(ILogger logger, Exception exception);
}
