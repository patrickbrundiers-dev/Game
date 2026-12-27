# Datenbankschema

Aktuelle Version: **2**. Vorgehen: [ADR 0004](adr/0004-sqlite-migrations.md).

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
| `lake` | `id`, `polygons` | Große Seen, nur zur Anzeige |

`PRAGMA application_id` ist `0x57444F4D` („WDOM“).

## Verlauf

| Version | Migration | Änderung |
| --- | --- | --- |
| 1 | `0001_initial` | Tabelle `metadata` |
| 2 | `0002_world` | Länder, Provinzen, Besitz, Geometrie und Seen. Vorhandene Daten bleiben unverändert. |
