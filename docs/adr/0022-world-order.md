# 0022: Eigene Ziele der KI nach den Plänen des Szenarios

Status: Angenommen, 27.12.2026. Ergänzt [ADR 0015](0015-army-groups-and-ai.md) und [ADR 0016](0016-diplomacy.md).

## Entscheidung

- **Beginn als Daten:** `order` im Szenario nennt den Tag, ab dem die neuen Regeln gelten (1. Januar 1946), und die Zahl der Großmächte (6).
  Davor bleiben Verträge und Kriegsziele der Geschichte maßgeblich, danach gelten die Kriegsziele nicht mehr.
- **Verhältnis mit Gründen:** Was ein Land von einem anderen hält, ist eine Summe von -100 bis 100. Fast alle Gründe folgen aus der Lage:
  Krieg, Heimatgebiet in fremder Hand, Eroberer, Bündnis, gemeinsamer Feind. Gespeichert werden nur **Erinnerungen** an Überfall, Besatzung,
  Hilfe, Vertragsbruch und frühere Kriege. Sie verblassen in 15 bis 40 Jahren.
- **Rivalen:** Jede Großmacht sieht ihren Rivalen in der stärksten anderen, die sie nicht mag. So finden sich mehrere gegen die stärkste zusammen.
- **Bündnisse auf Zeit:** Die KI verbündet sich für zehn Jahre mit einem Land, das denselben Gegner hat, höchstens mit vieren. Bündnisse
  mit einem Rivalen kündigt sie.
- **Krieg:** Alle 90 Tage prüft ein Land seine Gegner (Verhältnis bis -40). Je schlechter das Verhältnis, desto weniger Übermacht verlangt es.
  Verbündete mit demselben Gegner zählen zu drei Vierteln mit. Nach einem Krieg ruht es 8 bis 13 Jahre und tritt
  höchstens einem Verbündeten bei. Denselben Gegner greift es erst nach 20 Jahren wieder an, bei eigenem Heimatgebiet früher.
- **Begrenzte Kriege:** Der Verlierer tritt besetzte Provinzen ab, bevor er ganz untergeht, und der Sieger nimmt das an.
- **Unruhe:** Besetzte Länder werden mit der Zeit wieder unabhängig, umso schneller, je mehr fremdes Gebiet der Besatzer hält. Eine Division
  je 1,5 Millionen Einwohner hält sie ruhig. Das gilt auch für den Spieler. Beide Seiten halten danach zehn Jahre Frieden.
- Die KI handelt weiter nur über Befehle und sieht nichts, was der Spieler nicht auch sieht.

## Alternativen

- Weitere Kriegsziele mit Datum: bis 2200 frei erfunden und nach dem ersten anderen Kriegsausgang sinnlos.
- Zufällige Ereignisse: schwer nachvollziehbar. Mit Gründen kann der Spieler sehen, warum er angegriffen wird.
- Ohne Unruhe: Im Kontrolllauf aus M9 blieb nach 1960 ein Reich übrig, dem niemand gewachsen war.

## Folgen

- Die Weltkarte ändert sich nach 1946 in jedem Durchlauf anders.
- Neue Länder entstehen nur aus Kolonien, die im Szenario stehen, siehe [ADR 0030](0030-colonies-and-dependent-states.md) (bis M17 gar nicht).
- Weltanschauung und Regierungsform zählen noch nicht zum Verhältnis.
