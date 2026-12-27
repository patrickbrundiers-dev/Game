# Regeln für Agenten

Sie gelten für alle automatisierten Entwicklungsagenten in diesem Repository.

## Arbeitsweise

- Zuerst README und die passenden Dokumente unter `docs/` lesen und den tatsächlichen Stand prüfen.
- Nur freigegebene Aufgaben bearbeiten. Nach jedem Meilenstein folgt ein Bericht, dann wird auf die Freigabe gewartet.
- Unsicherheiten und Widersprüche melden, statt Annahmen als Tatsachen umzusetzen.
- Keine Änderung an der Kernarchitektur ohne Freigabe. Entscheidungen stehen als ADR unter `docs/adr/`.
- Funktionen nie stillschweigend entfernen, Platzhalter nie als fertig melden.

## Architektur

- Godot zeigt an. Spielregeln gehören in `WorldDominion.Simulation`, die weder Godot noch SQLite kennt.
- Kein versteckter globaler Zustand. Stabile IDs für alles, siehe [ADR 0005](docs/adr/0005-stable-ids.md).
- Länder, Einheiten, Technologien und Ereignisse sind Daten. Kein Sonderfall für einzelne Länder im Code.
- Die Simulation ist deterministisch: feste Reihenfolge, Zufall nur mit gespeichertem Startwert, unabhängig von der Bildrate.
- KI-Entscheidungen müssen sich nachvollziehen lassen.

## Qualität

- Jede Funktion hat Tests, jeder behobene Fehler einen Test, der ihn nachstellt.
- Schemaänderungen nur mit Migration und Eintrag in `docs/database-schema.md`.
- Eingabedaten prüfen, Fehler nie verschlucken, lange Vorgänge abbrechbar machen.
- Aussagen zur Leistung mit Messungen belegen.
- Vor dem Commit: `dotnet build -c Release`, `dotnet test -c Release`, `dotnet format --verify-no-changes`.

## Daten und Sicherheit

- Fremde Daten nur mit geklärter Lizenz und Eintrag in [Daten und Lizenzen](docs/DATA_AND_LICENSES.md).
- Nichts aus anderen Spielen übernehmen.
- Keine Zugangsdaten im Repository, keine Telemetrie, keine Netzwerkzugriffe im Spiel.
- Neue kostenpflichtige Abhängigkeiten nur mit Zustimmung.

## Git

- Branches nach [ADR 0007](docs/adr/0007-branching.md): Feature-Branches von `develop`, nie direkt auf `main`, keine Force-Pushes.
- Kleine, verständliche Commits. Gemergt wird nach Freigabe durch den Auftraggeber.
- Eine Prüfung durch einen zweiten Agenten ist willkommen, aber keine Bedingung für die Abnahme.
- `CHANGELOG.md` und `ROADMAP.md` aktuell halten.
