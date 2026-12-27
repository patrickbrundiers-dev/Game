# 0004: SQLite mit nummerierten SQL-Migrationen

Status: Angenommen, 27.12.2026 (Freigabe von M0)

## Kontext

SQLite ist für Stammdaten und Persistenz vorgegeben. Jede Schemaänderung braucht eine Migration.

## Entscheidung

- Zugriff über `Microsoft.Data.Sqlite`, ohne ORM.
- Migrationen sind SQL-Dateien `NNNN_name.sql`, in `Infrastructure` eingebettet und lückenlos nummeriert.
- Alle fehlenden Migrationen laufen in einer Transaktion: Entweder gelingt alles oder die Datei bleibt unverändert.
- Jede angewendete Migration wird mit Prüfsumme gespeichert. Veröffentlichte Migrationen werden nie bearbeitet.
- `application_id` kennzeichnet eigene Dateien. Fremde Dateien und Dateien neuerer Spielversionen werden abgelehnt.

## Alternativen

- Entity Framework Core: mehr Komfort, aber zusätzliche Abhängigkeit und weniger Kontrolle bei großen Datenmengen.
- Fertige Migrationsbibliothek: Der eigene Code ist klein und vollständig getestet.

## Folgen

- Es gibt keine Rückwärtsmigration. Vor der ersten Migration eines Spielstands sollte M2 eine Sicherungskopie anlegen.
- Offen für M1/M2: Stammdaten und Spielstände voraussichtlich als getrennte Dateien mit eigenen Migrationsreihen.
