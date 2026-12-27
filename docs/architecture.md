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
build/               Skripte für Build und CI
docs/                Dokumentation, docs/adr/ enthält die Entscheidungen
src/                 Die sechs Module
tests/               Je Modul ein Testprojekt, dazu Architektur- und Integrationstests
WorldDominion.slnx   Solution für die tägliche Arbeit
```

`src/WorldDominion.Client/WorldDominion.Client.sln` gibt es nur, weil Godot 4.8 beim Export eine klassische `.sln`
neben dem Projekt verlangt.

## Öffentliche Schnittstellen in M0

| Schnittstelle | Modul | Zweck |
| --- | --- | --- |
| `GameTime` | Contracts | Spielzeit als ganze Stunden seit 01.01.1936 |
| `ISimulationSystem` | Simulation | Eine Gruppe von Spielregeln, pro Tick einmal aufgerufen |
| `SimulationEngine` | Simulation | Führt Ticks in fester Reihenfolge aus, abbrechbar und begrenzt |
| `IDatabaseInitializer` | Application | Datenbank anlegen oder aktualisieren |
| `GameBootstrapper` | Application | Startablauf, liefert `StartupReport` |
| `SqliteDatabaseInitializer`, `Migration` | Infrastructure | Umsetzung mit SQLite |
| `MapToolsCli` | MapTools | Befehl `init-db <pfad>` |

## Startablauf

1. `Main` (Client) baut Logging, Datenbank und `GameBootstrapper` zusammen.
2. `GameBootstrapper` lässt die Datenbank anlegen oder aktualisieren und erzeugt die Simulation.
3. `Main` zeigt den `StartupReport` an. Fehler werden geloggt und dem Spieler angezeigt.

## Logging

Alle Module verwenden `Microsoft.Extensions.Logging` mit benannten Feldern und festen Ereignisnummern
(1000er: Application, 2000er: Infrastructure). Der Client schreibt in die Godot-Ausgabe,
Godot legt sie zusätzlich unter `user://logs` ab.
