# 0012: Spielstände als eigene SQLite-Dateien

Status: Vorgeschlagen, 27.12.2026

## Entscheidung

- Jeder Spielstand ist eine eigene SQLite-Datei (`.wdsave`) mit eigener Kennung und eigenen Migrationen.
- Gespeichert wird der vollständige veränderliche Zustand (`GameSnapshot`), nicht das Szenario. Der Spielstand nennt die
  Szenario-ID, und alle Verweise werden beim Laden geprüft.
- Geschrieben wird in eine Nebendatei, die am Ende die alte ersetzt. Ein Abbruch zerstört keinen älteren Spielstand.
- Geladen wird eine Kopie. Ältere Formate werden in der Kopie aktualisiert, die Originaldatei bleibt unverändert.

## Alternativen

- Alle Spielstände in der Spieldatenbank: ein Schaden träfe alle, und Weitergeben wäre schwierig.
- JSON: lesbar, aber ohne die vorhandene Migrationstechnik und bei großen Spielständen langsamer.

## Folgen

- Ändern sich Provinz-IDs im Szenario, passen alte Spielstände nicht mehr. Das Spiel meldet das, statt falsch zu laden.
