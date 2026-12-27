# 0011: Befehle, Ereignisse und Bewegung

Status: Vorgeschlagen, 27.12.2026

## Entscheidung

- **Befehle:** Die Welt ändert sich nur durch Ticks und durch `GameCommand`. Spieler und später die KI verwenden dieselben
  Befehle, jeder nennt das Land, das ihn gibt. Ein Befehl wird ganz ausgeführt oder ohne Wirkung abgelehnt.
- **Ereignisse:** Die Simulation sammelt `GameEvent`-Einträge, die Oberfläche holt sie nach den Ticks ab. Es gibt keine
  Rückrufe aus der Simulation heraus, damit niemand mitten in einem Tick eingreift.
- **Bewegung:** Divisionen marschieren von Provinz zu Provinz. Die Dauer folgt aus der Entfernung der Mittelpunkte und der
  Tagesleistung des Einheitentyps, aufgerundet auf Stunden. Gesucht wird der kürzeste Weg, Gleichstand entscheidet die ID.
- **Zugang:** Bis es Krieg und Diplomatie gibt, bleiben Truppen im eigenen Land. Die Regel steht an einer Stelle.
- **Echtzeit:** `GameClock` rechnet Sekunden in Spielstunden um, höchstens 48 je Bild. Ist der Rechner zu langsam, läuft das
  Spiel langsamer, statt zu hängen.
- **Rechnen:** Entfernungen nutzen nur Grundrechenarten und die Wurzel. Kosinus und ähnliche Funktionen können je nach
  Rechner in der letzten Stelle abweichen und würden den Determinismus gefährden.

## Alternativen

- Freie Bewegung in Koordinaten: flüssiger, aber Fronten, Versorgung und KI würden deutlich aufwendiger.
- Aufzeichnung aller Befehle statt Zustand speichern: kleine Spielstände, aber jede Regeländerung macht sie unbrauchbar.

## Folgen

- Zwischen zwei Provinzen schätzt die Darstellung die Position. Spielregeln kennen nur die Provinz.
- Meerengen und Seetransport fehlen. Inseln sind über Land nicht erreichbar.
- Gelände und Straßen beeinflussen das Tempo noch nicht.
