# 0035: USA in Provinzen, geteilte Provinzen in alten Spielständen

Status: Vorgeschlagen, 01.01.2027. Ergänzt [ADR 0008](0008-map-data.md), [ADR 0012](0012-save-games.md) und [ADR 0022](0022-world-order.md).

## Ausgangslage

Die USA bestanden auf dem Festland aus einer einzigen Provinz. Eine Landung hätte das ganze Land auf einmal genommen, und jeder Atomschlag traf denselben Ort.

## Entscheidung

- **48 Provinzen, in der Regel ein Bundesstaat je Provinz**, mit Alaska und Hawaii. Maryland, Delaware und der District of Columbia bilden eine Provinz mit der Hauptstadt,
  Connecticut und Rhode Island eine weitere.
- **Die Summen der USA bleiben gleich** (Einwohner, 140 Fabriken, Rohstoffe). Die Aufteilung ändert die Karte und nicht die Stärke des Landes.
- **Jede neue Provinz nennt ihre frühere** (`formerly`, in der Zuordnung `wasOneProvince`). Daran erkennt das Spiel alte Spielstände. Es gibt keinen Sonderfall für die USA im Code.
- **Alte Spielstände werden beim Laden umgerechnet:** Besitz und Schäden gelten für alle Teile. Einwohner und Fabriken verteilen sich nach dem Anteil zu Beginn des Spiels. Truppen verteilen sich
  auf die Teile, Aufträge und Nachrichten gehen an den wichtigsten Teil. Wege durch die frühere Provinz enden an ihrem Rand.
- **Sehr milde Regierungen** beginnen auch nach 1946 keinen Krieg von sich aus, weder gegen Rivalen noch um verlorene Heimat. Verbündeten stehen sie weiter bei.

## Alternativen

- Wenige große Regionen: weniger Arbeit für den Rechner, aber unbekannte Grenzen und weiter sehr große Sprünge der Front.
- Alte Spielstände ablehnen: einfacher, hätte aber alle bisherigen Testspiele unbrauchbar gemacht.
- Umrechnung als Datenbankmigration: Eine Migration des Spielstands kennt das Szenario nicht, in dem die Anteile stehen.

## Folgen

- Das Format der Zuordnung ist 17, das des Szenarios 16, die Spieldatenbank hat Version 18. Das Schema der Spielstände bleibt 19.
- Andere große Länder lassen sich auf dieselbe Weise teilen.
- Die Umrechnung geht nur in eine Richtung: Ältere Spielversionen lesen neue Spielstände nicht.
