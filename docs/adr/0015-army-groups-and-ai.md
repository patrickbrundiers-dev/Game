# 0015: Armeegruppen und Computergegner

Status: Angenommen, 27.12.2026. Kriegsentscheidungen ergänzt durch [ADR 0016](0016-diplomacy.md).

## Entscheidung

- **Armeegruppen** sammeln Divisionen eines Landes unter einem Auftrag: ohne Auftrag, Front halten oder ein Land angreifen.
  Die Simulation verteilt die Divisionen auf die Grenze, im Krieg alle 6 Stunden, im Frieden täglich.
  Ein eigener Marschbefehl nimmt eine Division aus ihrer Gruppe.
- **Angriff nur mit Aussicht:** Eine Gruppe greift an, wenn ihre Kampfkraft auf der verfügbaren Frontbreite mit 115 % überwiegt.
- **Gleiche Regeln:** Die KI führt alle Länder außer dem des Spielers und ändert die Welt nur über `GameCommand`.
  Sie hat keine Vorteile und entscheidet einmal am Tag.
- **Keine Sonderfälle im Code:** Wie angriffslustig ein Land ist und ab wann es Kriege beginnt, steht im Szenario
  (`aggression`, `expansionFrom`). Alle 90 Tage prüft es den reichsten Nachbarn an Land und erklärt den Krieg, wenn die eigene
  Kampfkraft ausreicht.

## Alternativen

- Vorgegebener historischer Ablauf: vorhersehbar, bräche aber zusammen, sobald der Spieler eingreift.
- Oberfläche verteilt die Divisionen: verstößt gegen die Regel, dass Spielregeln nicht in der Oberfläche stehen.

## Folgen

- Der Verlauf ist an 1936 angelehnt, aber nicht historisch. Verträge, Garantien und Bündnisse kennt die KI nicht.
- Die KI sieht alle Truppen. Aufklärung fehlt.
