# World Dominion

Eigenständiges Grand-Strategy-Spiel für Windows, Zeitraum 1936–2026.
Aktueller Stand: **M0, technisches Fundament**. Es gibt noch keine Spielinhalte.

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
| [Datenbankschema](docs/database-schema.md) | Tabellen und Migrationen |
| [Repository-Analyse](docs/repository-analysis.md) | Ausgangslage vor M0 |
| [Änderungen](CHANGELOG.md) | Verlauf |
