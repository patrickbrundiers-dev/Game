# 0018: Seegebiete, Flotten und Seetransport

Status: Vorgeschlagen, 27.12.2026. Ersetzt aus [ADR 0017](0017-economy.md) die Flottenstärke je Land und die Regel zur Seeblockade.
Ergänzt [ADR 0011](0011-commands-events-movement.md), [ADR 0013](0013-war-and-combat.md) und [ADR 0015](0015-army-groups-and-ai.md).

## Entscheidung

- **Seegebiete:** 39 Gebiete liegen als zusätzliche Knoten im selben Graphen wie die Provinzen. Ein Ort (`PlaceId`) ist eine
  Provinz oder ein Seegebiet. Landnachbarn bleiben reine Landnachbarn.
- **Meerengen** (Ostsee, Bosporus, Gibraltar, Suez, Panama) haben Wächterprovinzen. Wer dort selbst steht oder einen
  Verbündeten hat, darf durch. Feinde des Wächters dürfen nie durch. Neutrale Wächter lassen Kriegführende nur Handel treiben.
- **Geschwader** sind Verbände wie Divisionen, bleiben aber auf See. Sie brauchen Erdöl, außer sie liegen in einem Gebiet mit
  eigenem Hafen. Gebaut werden sie nur von Ländern mit Küste.
- **Truppentransport** beginnt von selbst, wenn es keinen Landweg gibt. Einschiffen und Landen dauern je einen Tag, dazu
  kommt der Weg mit 500 km am Tag, auch zwischen Hafen und offener See. Sonst wäre jeder Zwischenhalt eine Abkürzung. Platz
  gibt es für eine Division und eine weitere je vier eigene Fabriken an der Küste.
- **Landungen** kämpfen mit halber Kraft. Scheitern sie, fahren die Truppen heim. Ohne Hafen gehen sie verloren.
- **Seeherrschaft:** Ein Gebiet ist für ein Land gesperrt, wenn die feindlichen Kriegsschiffe dort stärker sind als die eigenen
  und verbündeten. Dort verlieren Transporte stündlich Stärke, Handel und Nachschub laufen nicht hindurch.
- **Seegefechte** beginnen, sobald Feinde im selben Gebiet sind. Wer verliert, weicht in ein Nachbargebiet aus.
- **KI zur See:** Im Frieden liegen Flotten im Hafen. Im Krieg bewertet die KI Gebiete nach Transporten, Häfen, Industrie und
  Entfernung und sichert zuerst die eigene Hauptküste. Alle zehn Tage prüft sie eine Landung mit höchstens acht Divisionen. Ein
  Zwölftel der Truppen bewacht die Küste, wenn Feinde landen können.
- **KI an Land:** Ein Land greift zuerst den schwächsten Gegner an, wenn es selbst nicht schwächer ist. An den anderen Fronten hält
  es, bis die Heeresgruppe dort so stark ist wie das ganze Heer des Gegners.
- **Ältere Spielstände** bekommen beim Laden die Flotten des Szenarios für alle Länder, die es noch gibt.

## Alternativen

- Freie Bewegung auf See mit Koordinaten: genauer, aber aufwendig für KI, Kampf und Anzeige.
- Schiffe einzeln oder nach Klassen: sinnvoll erst mit Forschung und Ausrüstung. Die Daten erlauben schon mehrere Schiffsarten.
- Transporter als eigene, zu bauende Einheiten: mehr Verwaltung ohne neue Entscheidungen.

## Folgen

- U-Boote, Handelsschiffe, Konvois, Marineflieger und Hafengrößen fehlen.
- Seewege führen über die Mitte der Gebiete. Die Fahrtdauer ist daher nur ungefähr richtig, und Linien können Land schneiden.
- Im Szenario sind höchstens 64 Seegebiete möglich.
