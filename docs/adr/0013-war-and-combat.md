# 0013: Krieg, Kämpfe und Kapitulation

Status: Angenommen, 27.12.2026. Zugang und Bündnisse ergänzt durch [ADR 0016](0016-diplomacy.md).

## Entscheidung

- **Besitz und Kontrolle sind getrennt.** Jede Provinz hat einen rechtlichen Besitzer und ein Land, das sie hält. Eine Eroberung
  ändert nur die Kontrolle, erst die Kapitulation ändert den Besitz.
- **Krieg** besteht immer zwischen genau zwei Ländern. Truppen betreten eigenes Gebiet und Gebiet, das ein Kriegsgegner hält.
  Das ersetzt die Zugangsregel aus [ADR 0011](0011-commands-events-movement.md).
- **Kein Zufall.** Gleiche Lage, gleiches Ergebnis. Gerechnet wird nur mit ganzen Zahlen.
- **Schlacht:** Sie entsteht, wenn eine Division in eine verteidigte Provinz marschieren will, und wird nicht gespeichert,
  sondern stündlich aus den Marschzielen abgeleitet. Je Seite kämpfen 6 Divisionen, dazu 3 je weiterer Angriffsrichtung.
- **Organisation und Stärke:** Kämpfe kosten vor allem Organisation, ein Sechstel davon als Stärke. Der Angreifer bricht unter
  20 % Organisation ab, der Verteidiger zieht sich bei 0 zurück. Ohne freie Nachbarprovinz oder unter 5 % Stärke ist die
  Division verloren.
- **Kapitulation:** Gewertet werden gehaltene Provinzen (70 %, Fabriken zählen mehr) und die Hauptstadt (30 %). Bei 60 % gibt
  das Land auf. Provinzen gehen an das Land, das sie hält, der Rest an den Sieger mit dem größten Anteil.

## Alternativen

- Würfelwurf mit gespeichertem Startwert: bleibt deterministisch, macht Ausgleich und Tests aber schwerer. Später möglich.
- Eroberung ändert sofort den Besitz: einfacher, lässt aber keine Befreiung und keine Besatzung zu.

## Folgen

- Bündnisse, Friedensverhandlungen und Durchmarschrechte fehlen. Zwei Länder mit demselben Gegner sind keine Verbündeten.
- Gelände, Wetter, Flüsse und Befestigungen wirken noch nicht.
