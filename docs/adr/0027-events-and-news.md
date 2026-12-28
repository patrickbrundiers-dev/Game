# 0027: Ereignisse mit Auswahl und Weltzeitung

Status: Vorgeschlagen, 28.12.2026. Ergänzt [ADR 0003](0003-deterministic-simulation.md), [ADR 0021](0021-research.md) und [ADR 0022](0022-world-order.md).

## Entscheidung

- **Ereignisse sind Daten des Szenarios:** Texte, Auslöser, Bedingungen, Antworten und Folgen stehen in `world-1933.source.json`. Im Code gibt es keine
  Regel für ein einzelnes Land.
- **Drei Auslöser:** ein Datum in einem bestimmten Land, der Zufall in jedem Land, oder die Entscheidung eines anderen Landes.
- **Bedingungen** prüfen zum Beispiel Frieden, Zahl der Fabriken, Geld, Großmacht, Technologie oder ein Bündnis. Passt etwas nicht, bleibt das Ereignis
  aus. Ein Datum hat deshalb ein Fenster, in dem es nachgeholt wird.
- **Folgen** kommen aus einer festen Liste: Geld, Geschenk, Einwohner, Fabriken, Schäden, Verbesserung auf Zeit, Verhältnis, Unruhe, Garantie, Krieg,
  weiteres Ereignis. Geld zählt in Tageseinnahmen, damit ein Ereignis für kleine und große Länder gleich viel bedeutet.
- **Eine Antwort je Ereignis ist immer möglich,** auch ohne Geld. Das prüft der Import. Nach 30 Tagen gilt die Antwort mit dem größten Gewicht.
- **Die KI** wählt mit demselben Befehl `DecideEvent` und zieht nach Gewicht. Geschichtliche Entscheidungen haben meist 85 bis 97 %.
- **Zufall bleibt berechenbar:** Der Generator SplitMix64 hat einen einzigen Zustand, der im Spielstand steht. Jedes neue Spiel bekommt eine andere Zahl.
  Gleiche Zahl und gleiche Befehle ergeben den gleichen Verlauf, auch nach dem Laden.
- **Nachrichten schreibt der Spielkern mit,** als Art, Länder, Zahl und Gewicht, ohne Text. Kleine werden nach drei Jahren vergessen, große nie.
  Die Anwendung stellt daraus die Monatsausgabe zusammen, die Oberfläche schreibt die Sätze.
- **Ländernamen** haben eine grammatische Form, damit „in der Schweiz“ und „die Vereinigten Staaten helfen“ stimmen.

## Alternativen

- Ein Fokusbaum je Land wie in anderen Spielen: ausgeschlossen, weil jedes Land eigene Regeln bräuchte.
- Skripte in den Daten: mächtiger, aber schwer zu prüfen und unsicher.
- Fertige Texte im Spielstand: größer, und spätere Korrekturen der Texte kämen nicht an.

## Folgen

- Zwei neue Spiele verlaufen nicht mehr gleich.
- Verfolgung und Massenmord der 1930er Jahre stehen als sachliche Nachrichten in der Zeitung. Sie haben keine Auswahl und keinen Vorteil im Spiel.
- Neue Ereignisse brauchen nur einen Eintrag im Szenario und einen neuen Bau der Karte.
