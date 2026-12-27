# 0023: Luftwaffe

Status: Angenommen mit M11, 27.12.2026. Ergänzt [ADR 0013](0013-war-and-combat.md), [ADR 0014](0014-production-and-supply.md) und [ADR 0021](0021-research.md).

## Entscheidung

- **Ein Geschwader ist eine Division** mit der Klasse `Air`, wie schon Schiffe. Produktion, Unterhalt, Ersatz, Modernisierung, Forschung und
  Speichern gelten damit ohne neue Regeln. Es steht für etwa 120 Flugzeuge.
- **Flugplätze:** Jede Provinz hat Platz für zwei Geschwader und eines mehr je Fabrik. Verlegt wird in gerader Linie zu eigenen und
  verbündeten Provinzen. Fällt der Flugplatz, flieht das Geschwader mit Verlusten oder geht verloren. Flugzeuge halten keine Provinz.
- **Aufgabe statt Ziel:** Der Spieler wählt Luftkampf, Erdkampf, Fabriken bombardieren, Schiffe angreifen oder Ruhe. Das Ziel sucht sich das
  Geschwader täglich um 12 Uhr selbst: das lohnendste in Reichweite, wobei jedes weitere Geschwader den Wert des Ziels senkt.
- **Luftkampf ohne Zufall:** Jäger fliegen dorthin, wo die meisten Angreifer sind. Je größer der Anteil der gegnerischen Kraft, desto weniger
  kommt durch, höchstens 80 % werden aufgehalten. Danach verlieren beide Seiten Stärke.
- **Bomben** legen bis zu 80 % der Fabriken einer Provinz still. Bomber einer Seite greifen gemeinsam das größte Industriegebiet in
  Reichweite an, bis drei Viertel stillstehen. Je Tag wird 0,5 % repariert. Fabriken werden nicht zerstört.
- **KI:** Sie baut ein Geschwader auf drei Divisionen, stellt es in Reichweite der Front auf und schützt mit jedem dritten Jagdgeschwader die
  Hauptstadt. Sie handelt nur über Befehle.
- **Ältere Spielstände** bekommen beim Laden die Geschwader des Szenarios in ihrer neuesten Bauart und das bis dahin übliche Wissen.
- Die Angriffe des letzten Tages zeigt die Karte als Bögen. Sie werden nicht gespeichert.

## Alternativen

- Einzelne Flugzeuge oder Staffeln: zu viele Einheiten für eine Weltkarte.
- Luftzonen mit fester Zuteilung: zusätzliche Karte und viel Handarbeit für den Spieler.
- Zerstörte Fabriken: Ein verlorener Luftkrieg wäre nicht mehr aufzuholen.

## Folgen

- Flugzeugträger bleiben Schiffe mit eigenen Kampfwerten. Flugzeuge starten nicht von ihnen.
- Wer weder Jäger noch Reichweite hat, ist Bomben ausgeliefert. Flugabwehr am Boden steckt nur als fester Verlust in den Angriffen.
