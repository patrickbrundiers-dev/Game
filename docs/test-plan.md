# Testplan

| Testart | Projekt | Prüft |
| --- | --- | --- |
| Unit | je Modul `WorldDominion.<Modul>.Tests` | Verhalten eines Moduls |
| Integration | `WorldDominion.IntegrationTests` | Zusammenspiel mehrerer Module, mit echter SQLite-Datei |
| Architektur | `WorldDominion.Architecture.Tests` | Erlaubte Abhängigkeiten |
| Smoke | `build/smoke-test.ps1` in der CI | Godot-Projekt und exportierte EXE starten wirklich |
| Determinismus | `WorldDominion.Simulation.Tests` | Gleiche Ticks, gleiches Ergebnis |
| Benchmarks | ab M1 | Kartenauswahl, Darstellung, Tick-Dauer mit realistischen Mengen |

Der Client hat kein xUnit-Projekt, weil seine Klassen eine laufende Godot-Umgebung brauchen. Er enthält keine Spielregeln
und wird über den Smoke-Test geprüft.

## Geforderte Tests

| Thema | Meilenstein | Stand |
| --- | --- | --- |
| Simulationszeit | M0 | Kalender, Schaltjahr, Grenzen, Tick-Ablauf |
| Datenbankmigration | M0 | Neuanlage, Aktualisierung mit Daten, Abbruch, fremde und neuere Dateien |
| Deterministische Simulation | M0, erweitert in M2 | Aufteilung der Ticks ändert nichts |
| Kartenimport | M1 | offen |
| Provinz- und Länderzuordnung | M1 | offen |
| Einheitenbewegung | M2 | offen |
| Savegame | M2 | offen |

## Regeln

- Ein Meilenstein ist erst fertig, wenn die CI unter Linux und Windows grün ist.
- Jeder behobene Fehler bekommt einen Test, der ihn vorher nachstellt.
- Tests werden nicht abgeschaltet, um die CI grün zu bekommen.
