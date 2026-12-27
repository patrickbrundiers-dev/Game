# 0021: Forschung, Technologiebaum bis 2200, Modernisierung

Status: Vorgeschlagen, 27.12.2026. Ergänzt [ADR 0013](0013-war-and-combat.md), [ADR 0015](0015-army-groups-and-ai.md) und
[ADR 0017](0017-economy.md).

## Entscheidung

- **Baum als Daten:** Technologien stehen im Szenario mit Zweig, Jahr, Preis, Voraussetzungen und Wirkungen. Das Programm kennt keine einzelne.
- **Forschungspunkte je Tag:** 0,5 + Wurzel aus der Zahl der Fabriken, mal Forschungsbonus. Die Wurzel hält kleine Länder in Reichweite.
  Sie wird ganzzahlig berechnet, damit jeder Rechner dasselbe Ergebnis bekommt.
- **Preis:** 40 % Aufschlag je Jahr vor der Zeit, 6 % Nachlass je Land, das die Technologie kennt (höchstens zehn), ein Fünftel weniger in
  starken Zweigen des Landes.
- **Ursprungsländer:** Eine Technologie kann Länder mit einem eigenen Jahr nennen. Für sie zählt dieses Jahr, und sie zahlen ein Fünftel weniger.
  **Landesentwicklungen** (`national`) sind für alle anderen gesperrt. Der Baum prüft, dass dadurch niemand stecken bleibt.
- **Liste:** Wer eine entfernte Technologie wählt, bekommt alle Voraussetzungen mit. Fortschritt bleibt beim Abbrechen erhalten. Bei leerer
  Liste wählen die Forscher selbst, auf Wunsch abschaltbar. Die KI nutzt dieselbe Regel.
- **Wirkungen** addieren sich: Angriff, Abwehr und Tempo je Truppenart, Industrie, Förderung, Bau, Forschung.
- **Neue Truppentypen** brauchen eine Technologie und haben einen Nachfolger. Ein Anteil der Fabrikarbeit (anfangs 15 %) rüstet alte Divisionen
  für die halben Kosten um. `protection` senkt ihre Verluste.
- **KI:** stellt nur aktuelle Typen auf und verlegt überzählige Divisionen von ruhigen Grenzen an die Front.
- **Gefallene** fehlen nicht mehr für immer, sondern verschwinden über 20 Jahre aus der Rechnung.
- **Ältere Spielstände** bekommen beim Laden das Wissen, das zu ihrem Datum üblich ist.

## Alternativen

- Eigener Baum je Land: 78 Bäume wären nicht zu pflegen. Ein gemeinsamer Baum mit Ursprungsländern und Landesentwicklungen zeigt die
  Unterschiede mit einem Bruchteil der Daten.
- Technologien nur nach Datum freigeben: keine Entscheidung für den Spieler.
- Forschungspunkte proportional zu den Fabriken: Große Länder wären nach 50 Jahren uneinholbar.

## Folgen

- Eroberte Länder geben ihre Landesentwicklungen nicht weiter. Tausch und Spionage fehlen.
- Wirkungen und Preise sind Schätzungen, siehe [Technologien und ihre Herkunft](../technologies.md).
