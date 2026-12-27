# Datenbankschema

Aktuelle Version der Spieldatenbank: **3**, der Spielstände: **1**. Vorgehen: [ADR 0004](adr/0004-sqlite-migrations.md).

## Neue Migration anlegen

1. Datei `src/WorldDominion.Infrastructure/Persistence/Migrations/NNNN_name.sql` mit der nächsten Nummer anlegen.
2. Test für die Übernahme vorhandener Daten schreiben.
3. Dieses Dokument ergänzen.

## Tabellen

| Tabelle | Spalten | Zweck |
| --- | --- | --- |
| `schema_migrations` | `version`, `name`, `checksum`, `applied_at_utc` | Angewendete Migrationen, vom Programm selbst angelegt |
| `metadata` | `key`, `value` | Kennung, Name, Beginn und Prüfsumme des importierten Szenarios |
| `country` | `id`, `name`, `official_name`, `government`, `capital_*`, `color_rgb`, `playable` | Länder |
| `province` | `id`, `name`, `area_km2` | Provinzen |
| `province_ownership` | `province_id`, `valid_from_hour`, `country_id` | Besitzer ab einer Spielstunde |
| `province_geometry` | `province_id`, `polygons` | Form der Provinz als Binärblock |
| `unit_type` | `id`, `name`, `symbol`, `km_per_day` | Arten von Divisionen |
| `division_start` | `id`, `name`, `short_name`, `unit_type_id`, `country_id`, `province_id` | Aufstellung zu Beginn |
| `lake` | `id`, `polygons` | Große Seen, nur zur Anzeige |

`PRAGMA application_id` ist `0x57444F4D` („WDOM“).

## Verlauf

| Version | Migration | Änderung |
| --- | --- | --- |
| 1 | `0001_initial` | Tabelle `metadata` |
| 2 | `0002_world` | Länder, Provinzen, Besitz, Geometrie und Seen. Vorhandene Daten bleiben unverändert. |
| 3 | `0003_units` | Einheitentypen und Aufstellung. Das Szenario wird beim nächsten Start neu importiert. |

## Spielstände

Eigene Dateien `save-<Name>.wdsave` unter `user://saves`, siehe [ADR 0012](adr/0012-save-games.md).
Migrationen liegen in `Persistence/SaveMigrations/`, `PRAGMA application_id` ist `0x57445356` („WDSV“).

| Tabelle | Spalten | Zweck |
| --- | --- | --- |
| `game` | `scenario_id`, `hour`, `player_id`, `next_division_id` | Genau eine Zeile |
| `province_owner` | `province_id`, `country_id` | Aktueller Besitz |
| `division` | `id`, `name`, `short_name`, `unit_type_id`, `country_id`, `province_id`, `stage_hours_left` | Alle Divisionen |
| `division_path` | `division_id`, `step`, `province_id` | Noch zu marschierende Provinzen |

| Version | Migration | Änderung |
| --- | --- | --- |
| 1 | `0001_initial` | Alle Tabellen |
