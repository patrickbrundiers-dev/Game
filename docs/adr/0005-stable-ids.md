# 0005: Stabile, sprechende IDs

Status: Vorgeschlagen, 27.12.2026. Umsetzung in M1 mit dem ersten Datentyp, der IDs braucht.

## Kontext

Spielstände, Ereignisse und Daten verweisen über Jahre auf dieselben Länder, Provinzen und Einheiten.

## Entscheidung

- Stammdaten (Länder, Provinzen, Technologien, Einheitentypen) bekommen feste Text-IDs aus den Datendateien,
  zum Beispiel `country.germany`. Sie werden nie umbenannt oder neu vergeben.
- Im Spiel erzeugte Objekte (Divisionen, Armeen) bekommen fortlaufende Zahlen. Der Zähler ist Teil des Spielstands.
- Jede Art von ID ist ein eigener C#-Typ, damit eine Provinz-ID nicht als Länder-ID durchgeht.
- Für schnelle Zugriffe darf die Simulation beim Laden interne Indizes vergeben. Diese werden nie gespeichert.

## Alternativen

- GUIDs: eindeutig, aber schlecht lesbar, und zufällig erzeugte GUIDs brechen den Determinismus.
- Dreibuchstabige Länderkürzel: Sie ändern sich zwischen 1936 und 2026, und die bekannten Kürzel anderer Spiele sollen nicht übernommen werden.
