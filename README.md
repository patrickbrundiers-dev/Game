# World Dominion

Eigenständiges Grand-Strategy-Spiel für Windows, Beginn am 1. Februar 1933, ohne festes Ende.
Aktueller Stand: **M22, Absprachen mit Verbündeten**. Land wählen, Technologien erforschen, Rohstoffe und Fabriken nutzen, Divisionen, Schiffe und Flugzeuge aufstellen und führen, Truppen übersetzen, Verträge schließen, sich mit Verbündeten absprechen, Krieg erklären, Länder erobern, Frieden diktieren, Kolonien freigeben, fremde Kriege und Aufstände unterstützen, mit Atomwaffen abschrecken, Geld leihen, Wirtschaftskrisen bekämpfen, über Ereignisse entscheiden, Zeitung lesen, speichern und laden. Die übrigen Länder führt der Computer.

## Voraussetzungen

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Godot 4.8, .NET-Version](https://godotengine.org/download), für Client und Export

## Bauen und testen

```
dotnet build
dotnet test
dotnet format --verify-no-changes
```

## Spiel starten

```
dotnet build src/WorldDominion.Client/WorldDominion.Client.csproj
godot --headless --path src/WorldDominion.Client --import
godot --path src/WorldDominion.Client
```

`godot` steht für die Godot-Programmdatei. Der Import ist nur beim ersten Mal nötig.
Mit `-- --smoke-test` am Ende beendet sich das Spiel nach dem Start selbst (Exit-Code 0 oder 1).

Bedienung: Mausrad zoomt, rechte oder mittlere Maustaste, Pfeiltasten und WASD verschieben.

| Eingabe | Wirkung |
| --- | --- |
| Linksklick | Division oder Provinz auswählen, mit Umschalttaste weitere Divisionen dazu. Eine Marke mit Zahl wählt alle Divisionen aus, für die sie steht. |
| Klick in die Übersichtskarte | Karte dorthin bewegen |
| Rechtsklick auf eine Provinz | Ausgewählte Divisionen marschieren dorthin, im Krieg greifen sie an. Ohne Landweg fahren sie über See. |
| Rechtsklick auf ein Seegebiet | Ausgewählte Geschwader fahren dorthin |
| P | Wirtschaft und Heer: Haushalt, Schulden, Wirtschaftskrise, Innenpolitik, Handel, Divisionen und Fabriken bauen, Heeresgruppen führen |
| Schaltflächen in der Infotafel | In eigenen Provinzen Fabriken und Festungen bauen, sonst mit dem ausgewählten Land verhandeln. „Krieg erklären“ verlangt einen zweiten Klick. |
| L | Alle Länder im Vergleich. Ein Klick auf eine Überschrift sortiert, ein Klick auf ein Land zeigt es auf der Karte. |
| Z | Weltzeitung mit allen bisherigen Ausgaben |
| Linksklick während einer Friedenskonferenz | Gibt die Provinz dem Land, das rechts gewählt ist. Ein zweiter Klick nimmt sie zurück. |
| Leertaste | Pause |
| 1 bis 5 | Geschwindigkeit: 1, 6, 24, 72 oder 168 Spielstunden je Sekunde |
| F5, F9 | Schnell speichern und laden |
| Esc | Menü |

## Benchmarks

```
dotnet run -c Release --project benchmarks/WorldDominion.Benchmarks -- --filter '*' --job short
```

## Windows-Version exportieren

Einmalig die Exportvorlagen für Godot 4.8 (.NET) installieren, dann:

```
mkdir -p artifacts/windows-x64
godot --headless --path src/WorldDominion.Client --export-release "Windows x64" ../../artifacts/windows-x64/WorldDominion.exe
```

Die CI erledigt das bei jedem Pull Request und stellt das Ergebnis als Artefakt `WorldDominion-windows-x64` bereit.

## Dokumentation

| Dokument | Inhalt |
| --- | --- |
| [Architektur](docs/architecture.md) | Module, Abhängigkeiten, Repository-Struktur, öffentliche Schnittstellen |
| [Entscheidungen](docs/adr/) | ADRs mit Begründung und Alternativen |
| [Roadmap](ROADMAP.md) | Meilensteine und Abnahmekriterien |
| [Implementierungsplan](docs/implementation-plan.md) | Schritte je Meilenstein |
| [Testplan](docs/test-plan.md) | Testarten und Zuordnung |
| [Kartendaten](docs/map-data.md) | Aufbau der Karte, neu bauen, Vereinfachungen |
| [Daten und Lizenzen](docs/DATA_AND_LICENSES.md) | Register aller fremden Daten und Bibliotheken |
| [Offene Fragen](docs/OPEN_QUESTIONS.md) | Was wann zu entscheiden ist |
| [Regeln für Agenten](AGENTS.md) | Arbeitsweise in diesem Repository |
| [Datenbankschema](docs/database-schema.md) | Tabellen und Migrationen |
| [Repository-Analyse](docs/repository-analysis.md) | Ausgangslage vor M0 |
| [Änderungen](CHANGELOG.md) | Verlauf |
