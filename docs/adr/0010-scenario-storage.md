# 0010: Szenario als JSON-Datei, zur Laufzeit in SQLite

Status: Angenommen, 27.12.2026 (Freigabe von M1)

## Entscheidung

- Das Szenario wird als JSON mit einer Zeile je Land und Provinz ausgeliefert. So bleiben Änderungen im Git-Vergleich lesbar.
- Beim Start wird es geprüft und in einer Transaktion in SQLite übernommen, aber nur, wenn sich die Prüfsumme geändert hat.
- Spieldaten, Besitzverhältnisse und Geometrie liegen in getrennten Tabellen.
- Besitz hat ein Beginndatum (`valid_from_hour`), damit spätere historische Wechsel ohne Schemaänderung möglich sind.
- Geometrie liegt als kompakter Binärblock vor, weil sie nur als Ganzes gelesen wird.

## Alternativen

- Fertige SQLite-Datei ausliefern: spart den Import, ist aber im Git-Vergleich nicht lesbar.
- Nur JSON: widerspricht der Vorgabe SQLite für Stammdaten.
- Punkte als einzelne Zeilen: rund 130.000 Zeilen ohne Nutzen, weil nie nach einzelnen Punkten gesucht wird.
