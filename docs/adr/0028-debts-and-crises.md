# 0028: Schulden, Zinsen und Wirtschaftskrisen

Status: Angenommen mit M16, 28.12.2026. Ergänzt [ADR 0017](0017-economy.md) und [ADR 0024](0024-population-and-money.md).

## Entscheidung

- **Der Geldgeber ist der Kapitalmarkt,** kein einzelnes Land. Schulden zählen in Prozent der Leistung, die alle Fabriken eines Landes in einem Jahr bringen.
- **Zinsen** steigen mit den Schulden und in einer Krise. Sie kommen vor Sozialem und Wissenschaft. Was die Kasse nicht zahlen kann, wird zu neuen Schulden.
- **Grenzen:** Bis 120 % leiht der Markt Geld. Ab 150 % ist ein Land im Frieden pleite, im Krieg warten die Gläubiger. Eine Staatspleite löscht alle
  Schulden, bringt eine schwere Krise und sperrt neue Kredite für fünf Jahre. Ein Land kann sie auch selbst erklären.
- **Eine Krise ist eine Zahl von 0 bis 1000** und nimmt den Fabriken bis zu 30 % Leistung. Sie verschlimmert sich einige Monate und vergeht dann.
  Aufrüstung und Kriegswirtschaft beschleunigen das, weil der Staat mehr bestellt.
- **Krisen beginnen durch Zufall.** Wahrscheinlicher werden sie durch Schulden über 60 % und durch Handelspartner in der Krise. Dafür zählt der
  Handel des Tages, dazu die Lage der Welt nach Fabriken. Nach einer Krise ist ein Land fünf Jahre sicher, in der Kriegswirtschaft beginnt keine.
- **Entscheidung der Regierung:** abwarten, Bauprogramme (15 % der Steuern, doppelt so schnell) oder Sparkurs (10 % mehr Steuern, halb so schnell).
- **Geändert wird alles einmal in 30 Tagen,** weil jede Änderung die Leistung aller Länder neu berechnen lässt.
- **Wer besiegt wird, verliert seine Schulden,** der Sieger übernimmt sie nicht. Befreite Länder beginnen ohne Schulden.
- **Werte und Startlage stehen im Szenario** (`finance`). Ohne diesen Block gibt es weder Kredite noch Krisen. Länder werden im Code nicht genannt.
- **Die KI** nutzt dieselben Befehle: Sie leiht im Krieg und in Not, tilgt aus einer vollen Kasse und wählt nach ihren Schulden zwischen Bauprogrammen und
  Sparkurs.

## Startlage 1933

Für 15 Länder folgt die Schwere der Krise dem Rückgang der Industrieproduktion bei Christina D. Romer, „Great Depression“, Tabelle 2, zum Beispiel USA
46,8 %, Deutschland 41,8 %, Großbritannien 16,2 %. Der größte Rückgang entspricht 1000. Alle anderen Krisen und alle Schulden sind eigene Schätzungen.
Die Sowjetunion hatte eine Planwirtschaft und beginnt deshalb ohne Krise.

## Alternativen

- Kredite zwischen einzelnen Ländern: anschaulicher, braucht aber Verträge, Mahnungen und Regeln für besiegte Gläubiger. Später möglich.
- Krisen nur als Ereignisse: könnten nicht über den Handel wandern.
- Inflation und Währungen: zu viel für den Nutzen im Spiel.

## Folgen

- Alle Länder in der Krise bringen 1933 weniger Leistung als in M15. Die Aufrüstung beginnt langsamer.
- Ältere Spielstände laufen ohne Schulden und ohne Krise weiter, neue Krisen können dort entstehen.
