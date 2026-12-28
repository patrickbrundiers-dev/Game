# Architektur

## Leitgedanke

Die Simulation ist eine reine C#-Bibliothek. Sie kennt weder Godot noch SQLite noch die Systemzeit.
Godot zeigt an und nimmt Eingaben entgegen, entscheidet aber keine Spielregel.

## Module und erlaubte Abhängigkeiten

```mermaid
graph TD
    Client[Client: Godot] --> Application
    Client --> Infrastructure
    Client --> Contracts
    MapTools[MapTools: Kommandozeile] --> Application
    MapTools --> Infrastructure
    Infrastructure[Infrastructure: SQLite, Dateien] --> Application
    Application[Application: Abläufe] --> Simulation
    Application --> Contracts
    Simulation[Simulation: Spielregeln] --> Contracts
```

| Modul | Aufgabe | Darf verwenden |
| --- | --- | --- |
| Contracts | Gemeinsame Werttypen ohne Logik der Spielregeln | nur .NET-Basisbibliothek |
| Simulation | Spielregeln, Ticks | Contracts |
| Application | Abläufe wie Start, später Zeitsteuerung und Speichern; definiert Schnittstellen nach außen | Contracts, Simulation |
| Infrastructure | Setzt diese Schnittstellen mit SQLite und Dateien um | Application, Contracts |
| MapTools | Bereitet Karten- und Stammdaten auf | Application, Contracts, Infrastructure |
| Client | Darstellung, Eingabe, Zusammenbau der Module | Application, Contracts, Infrastructure |

Der Client greift bewusst nicht direkt auf die Simulation zu.

### Wie die Grenzen gesichert sind

- `DisableTransitiveProjectReferences`: Nicht freigegebene Module sind im Code nicht sichtbar, ein Verstoß ist ein Compilerfehler.
- `WorldDominion.Architecture.Tests` vergleicht die Projektverweise mit der Tabelle oben und verbietet Godot außerhalb des Clients.
- `BannedSymbols.txt` verbietet in der Simulation Systemzeit, `System.Random` und zufällige GUIDs.

## Repository-Struktur

```
.github/workflows/   CI
benchmarks/          Leistungsmessungen
build/               Skripte für Build und CI
data/scenarios/      Von Hand gepflegte Zuordnung der Karte
docs/                Dokumentation, docs/adr/ enthält die Entscheidungen
src/                 Die sechs Module
tests/               Je Modul ein Testprojekt, dazu Architektur- und Integrationstests
WorldDominion.slnx   Solution für die tägliche Arbeit
```

`src/WorldDominion.Client/WorldDominion.Client.sln` gibt es nur, weil Godot 4.8 beim Export eine klassische `.sln`
neben dem Projekt verlangt.

## Öffentliche Schnittstellen

| Schnittstelle | Modul | Zweck |
| --- | --- | --- |
| `GameTime` | Contracts | Spielzeit als ganze Stunden seit 01.02.1933 |
| `CountryId`, `ProvinceId`, `SeaZoneId`, `PlaceId`, `DivisionId`, `ArmyGroupId`, `GoodId` | Contracts | Stabile IDs, je Art ein eigener Typ. `PlaceId` ist eine Provinz oder ein Seegebiet. |
| `WorldData` | Contracts | Vollständiges Szenario: Länder, Provinzen, Seegebiete, Meerengen, Besitz, Geometrie, Seen |
| `CountryInfo`, `ProvinceInfo`, `SeaZoneInfo`, `BorderSegment` | Contracts | Was die Oberfläche anzeigt |
| `GameCommand`, `CommandResult`, `GameEvent` | Contracts | Befehle an die Simulation, ihr Ergebnis und Ereignisse |
| `Treaty`, `DiplomaticOffer`, `WarGoal` | Contracts | Verträge, Angebote und Kriegsziele |
| `GoodDefinition`, `EconomyInfo`, `BudgetInfo`, `GoodInfo` | Contracts | Güter, Haushalt, Lager und Aufträge eines Landes |
| `DivisionInfo`, `ArmyGroupInfo`, `BattleInfo`, `GameSnapshot` | Contracts | Divisionen, Armeegruppen und Schlachten zur Anzeige, vollständiger Zustand zum Speichern |
| `ISimulationSystem` | Simulation | Eine Gruppe von Spielregeln, pro Tick einmal aufgerufen |
| `SimulationEngine` | Simulation | Führt Ticks in fester Reihenfolge aus, abbrechbar und begrenzt |
| `GameSimulation` | Simulation | Ganze Welt: Zeit, Länder, Provinzen, Divisionen, Befehle |
| `WorldState`, `ProvinceGraph` | Simulation | Besitz der Provinzen, Nachbarschaft und Wegsuche |
| `IDatabaseInitializer`, `IWorldDataStore` | Application | Datenbank vorbereiten, Szenario übernehmen und laden |
| `GameBootstrapper`, `GameSession` | Application | Startablauf und laufendes Spiel; einziger Zugang des Clients zu Spieldaten |
| `GameClock` | Application | Pause, Geschwindigkeit, Umrechnung von Echtzeit in Spielstunden |
| `ISaveGameStore` | Application | Spielstände schreiben, lesen und auflisten |
| `MapProjection`, `ProvinceLocator`, `BorderMap`, `LabelPlacer` | Application | Projektion, Provinz an einer Position, Grenzen, Platz für Namen |
| `SqliteDatabaseInitializer`, `SqliteWorldDataStore`, `SqliteSaveGameStore` | Infrastructure | Umsetzung mit SQLite |
| `WorldDataFile` | Infrastructure | Szenariodatei lesen, prüfen und schreiben |
| `MapToolsCli` | MapTools | Befehle `init-db`, `build-map`, `validate-map` |

## Startablauf

1. `Main` (Client) baut Logging, Datenbank und `GameBootstrapper` zusammen.
2. `GameBootstrapper` aktualisiert die Datenbank, übernimmt ein geändertes Szenario, lädt es und erzeugt die `GameSession`.
3. `MapView` und `MapLabels` zeichnen die Karte aus der `GameSession`. `MapTerrain` legt das Gelände darauf ([ADR 0019](adr/0019-terrain-and-art.md)).
4. Ein Klick wird in eine Position umgerechnet, `GameSession` nennt die Provinz, `InfoPanel` zeigt die Daten.
   Fehler beim Start werden geloggt und dem Spieler angezeigt.

## Ablauf während des Spiels

1. `Main` gibt in jedem Bild die vergangene Zeit an `GameSession.Update`. `GameClock` macht daraus Spielstunden.
2. `GameSimulation` rechnet diese Stunden einzeln. Danach holt `Main` die Ereignisse ab und zeichnet neu.
3. Klicks werden zu `GameCommand`. Die Simulation prüft sie und antwortet mit `CommandResult`.

## Reihenfolge der Regeln je Spielstunde

Zeit, Ablauf von Verträgen und Friedenskonferenzen, geplante Besitzwechsel, Ereignisse, Seeherrschaft, Kampf, Luftangriffe, Organisation und Versorgung, Bewegung, Kapitulation, Unruhe und Rufe nach Unabhängigkeit, abhängige Staaten, Einwohner, Wirtschaft, Innenpolitik, Forschung, Armeegruppen,
KI. Die Reihenfolge steht in `GameSimulation` und ist Teil des Ergebnisses. Alle Systeme teilen sich `GameState`, das nur innerhalb der Simulation sichtbar
ist. Regeln: [Krieg](adr/0013-war-and-combat.md), [Versorgung](adr/0014-production-and-supply.md), [Wirtschaft](adr/0017-economy.md),
[Armeegruppen und KI](adr/0015-army-groups-and-ai.md), [Diplomatie](adr/0016-diplomacy.md),
[See](adr/0018-naval.md), [Luft](adr/0023-air-force.md), [Einwohner und Geld](adr/0024-population-and-money.md), [eigene Ziele der KI](adr/0022-world-order.md),
[Gelände, Wetter und Festungen](adr/0025-land-weather-fortifications.md), [Friedenskonferenz](adr/0026-peace-conference.md), [Ereignisse und Zeitung](adr/0027-events-and-news.md),
[Schulden und Krisen](adr/0028-debts-and-crises.md),
[Innenpolitik](adr/0029-domestic-politics.md).

## Logging

Alle Module verwenden `Microsoft.Extensions.Logging` mit benannten Feldern und festen Ereignisnummern
(1000er: Application, 2000er: Infrastructure). Der Client schreibt in die Godot-Ausgabe,
Godot legt sie zusätzlich unter `user://logs` ab.
