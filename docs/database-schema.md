# Datenbankschema

Aktuelle Version: **1**. Vorgehen: [ADR 0004](adr/0004-sqlite-migrations.md).

## Neue Migration anlegen

1. Datei `src/WorldDominion.Infrastructure/Persistence/Migrations/NNNN_name.sql` mit der nächsten Nummer anlegen.
2. Test für die Übernahme vorhandener Daten schreiben.
3. Dieses Dokument ergänzen.

## Tabellen

| Tabelle | Spalten | Zweck |
| --- | --- | --- |
| `schema_migrations` | `version`, `name`, `checksum`, `applied_at_utc` | Angewendete Migrationen, vom Programm selbst angelegt |
| `metadata` | `key`, `value` | Allgemeine Angaben zur Datei, noch leer |

`PRAGMA application_id` ist `0x57444F4D` („WDOM“).

## Verlauf

| Version | Migration | Änderung |
| --- | --- | --- |
| 1 | `0001_initial` | Tabelle `metadata` |
