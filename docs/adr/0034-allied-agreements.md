# 0034: Absprachen mit Verbündeten

Status: Angenommen mit M22, 01.01.2027. Ergänzt [ADR 0016](0016-diplomacy.md), [ADR 0018](0018-naval.md) und [ADR 0032](0032-proxy-wars.md).

## Vorbild

- Die USA lieferten ihren Verbündeten im Zweiten Weltkrieg Güter für 50,1 Milliarden Dollar, etwa 17 % ihrer Kriegsausgaben. 31,4 Milliarden gingen an das Britische Weltreich,
  11,3 an die Sowjetunion ([Wikipedia](https://en.wikipedia.org/wiki/Lend-Lease)).
- In Teheran sagten die Westmächte Ende 1943 die Landung in Nordfrankreich bis Mai 1944 zu. Stalin versprach dafür eine gleichzeitige Offensive im Osten
  ([Office of the Historian](https://history.state.gov/milestones/1937-1945/tehran-conf)).

## Entscheidung

- **Eine Bitte ist ein Eintrag** zwischen zwei Verbündeten mit Art, Stand und Frist. Je Paar und Art gibt es nur einen. Er bleibt nach der Antwort stehen, damit niemand täglich neu fragt:
  60 Tage nach einer Absage, 180 nach einer Zusage für Bauten oder Truppen.
- **Waffen** nutzen die Hilfe aus ADR 0032: 10 % der Fabrikarbeit für den Staat, ein Jahr lang. Geld und Waffen an Verbündete verursachen keine Spannung.
- **Bauwünsche** (Festung, Fabrik, Division, Schiffe, Flugzeuge) kommen vorn in die vorhandene Bauliste oder Warteschlange des Verbündeten. Er bezahlt und behält, was entsteht.
- **Gemeinsame Landung:** Ort ist eine Küste eines gemeinsamen Gegners, der Tag liegt 30 Tage nach der Zusage. Jeder führt seine Truppen selbst. Das Spiel merkt sich nur, wer unterwegs war.
  Ein Land hat höchstens eine solche Abmachung.
- **Folgen für die Beziehung:** Eine Zusage und eine gemeinsame Landung zählen als Gefallen. Wer allein am Strand steht, wessen Waffen zu früh ausbleiben oder wem weniger als zehn Tage
  vorher abgesagt wird, vergisst das nicht.
- **Der Computer** nennt den Grund einer Absage: Misstrauen, eigener Bedarf, keine Truppen, zu gefährlich, kein Nutzen. Er bittet selbst um Waffen, wenn seine Gegner stärker sind, und um eine
  gemeinsame Landung, wenn das Ziel für ihn allein zu stark ist. Sein Wort bricht er erst, wenn er selbst vor dem Zusammenbruch steht.
- **Mildere Regierungen** (Korrektur zu ADR 0022 und 0029): Ist eine Regierung deutlich friedlicher als für ihr Land üblich, sucht sie keine Opfer mehr und verfolgt auch die Pläne der Vorgänger nicht.

## Alternativen

- Gemeinsames Oberkommando über fremde Divisionen: Es nähme dem Verbündeten die eigene Entscheidung und hätte alle Befehle berührt.
- Waffen als Gegenstände, die über Karte und See fahren: genauer, aber die Hilfe aus ADR 0032 rechnet bereits ohne Transportweg.
- Landung ohne festen Tag: Dann wüsste niemand, ob der andere noch kommt.

## Folgen

- Spielstände bekommen Schema 19 mit `ally_wish`. Ältere laufen ohne Absprachen weiter. Das Szenario ändert sich nicht.
- Um eine gemeinsame Offensive zu Lande kann man noch nicht bitten. Der Computer bittet den Spieler nur um Waffen und Landungen.
