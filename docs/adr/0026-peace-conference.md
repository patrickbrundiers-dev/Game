# 0026: Friedenskonferenz und Ländervergleich

Status: Angenommen mit M14, 28.12.2026. Ergänzt [ADR 0013](0013-war-and-combat.md), [ADR 0016](0016-diplomacy.md) und [ADR 0022](0022-world-order.md).

## Entscheidung

- **Kapitulation bleibt vorläufig wie bisher:** Jede Provinz gehört sofort dem, der sie besetzt hält. Danach öffnet sich für jeden dieser Eroberer eine
  Konferenz über seine Provinzen. Wer 14 Tage lang nichts entscheidet, behält alles.
- **Ein Befehl für die ganze Entscheidung,** `SettlePeace`: welche Provinz an wen geht, welcher Anteil der Steuern gezahlt wird, ob abgerüstet wird. Er
  gilt ganz oder gar nicht. Der Entwurf des Spielers (`PeaceDraft`) gehört zur Anwendung und wird nicht gespeichert.
- **Empfänger** sind der Verlierer, alle, die ebenfalls gegen ihn kämpften, Verbündete des Eroberers und Länder, deren Heimat unter den Provinzen ist.
- **Ein Land ohne Provinzen besteht nur wieder, wenn es seine Hauptstadt bekommt.** Es erhält Geld, Güter und ein kleines Heer nach denselben Regeln
  wie nach einem Aufstand. Befreite Länder merken sich die Hilfe.
- **Pflichten** gelten zehn Jahre: 0 bis 50 % der Steuern des Tages, nach dem Sold, und Abrüstung. Abgerüstete Länder haben je sechs Millionen
  Einwohner eine Division, mindestens zwei und höchstens zehn, stellen nichts auf, was Treibstoff braucht, schwimmt oder fliegt, und
  beginnen keinen Krieg. Ein neuer Krieg zwischen den beiden beendet die Pflichten.
- **KI:** Wer auf Eroberung aus ist oder das Land laut Szenario zum Ziel hatte, behält alles außer der Heimat lebender Verbündeter. Alle anderen geben
  jede Provinz an ihr Heimatland zurück, verlangen vom Verlierer 20 % der Steuern und rüsten ihn ab.
- **Ländervergleich:** `CompareCountries` liefert alle Zahlen einer Tabelle auf einmal. Sortiert wird in der Oberfläche.

## Alternativen

- Punkte je nach Beitrag zum Krieg, mit denen jeder Sieger Provinzen kauft: gerechter, aber schwerer zu verstehen. Hier entscheidet, wer besetzt hat.
- Zeit während der Konferenz anhalten: unnötig, die Oberfläche macht nur eine Pause, die der Spieler beenden kann.
- Abhängige Staaten statt freier Länder: kommt mit M18.

## Folgen

- Angriffslustige Länder verhalten sich wie vorher, daher bleibt das Gleichgewicht bis 1946 gleich.
- Kapituliert das Land des Spielers und lässt der Sieger es bestehen, geht das Spiel weiter.
- Die Sieger verhandeln nicht untereinander. Jeder entscheidet nur über das, was er selbst hält.
- Ein Frieden ohne Kapitulation läuft weiter über die beiden bisherigen Angebote.
