# 0029: Innenpolitik mit Parteien, Wahlen und Umstürzen

Status: Angenommen mit M17, 28.12.2026. Ergänzt [ADR 0022](0022-world-order.md), [ADR 0027](0027-events-and-news.md) und [ADR 0028](0028-debts-and-crises.md).

## Entscheidung

- **Sieben Bewegungen gelten für alle Länder:** Kommunisten, Sozialdemokraten, Liberale, Konservative, Nationalisten, Faschisten und Grüne. Jedes Land kann
  ihnen einen eigenen Namen geben, etwa „SPD“ oder „Labour“. Eine Bewegung hat Anhänger in Tausendsteln, zusammen sind es immer 1000.
- **Vier Regierungsformen:** Demokratie, autoritäre Herrschaft, Diktatur und Monarchie ohne Parlament.
- **Zufriedenheit ist eine Zahl von 0 bis 1000.** Sie nähert sich jeden Monat einem Ziel, das aus Gründen besteht, die der Spieler sieht: Rückhalt der
  Regierung, Ausgaben für Soziales, Wirtschaftskrise, Rüstung, Krieg, Gefallene, Feinde im Land, Regierungsform und Maßnahmen der Regierung.
  Unter 400 sinkt die Leistung der Fabriken, um höchstens 20 %, über 600 steigt sie leicht.
- **Anhänger wandern** zu radikalen Bewegungen, wenn die Menschen unzufrieden sind, weg von einer unbeliebten Regierung und mit einer Stimmung der Welt, die sich
  über die Jahrzehnte ändert. In einer Demokratie nutzt sich eine Regierung nach einigen Jahren ab.
- **Wahlen** gewinnt die stärkste Bewegung. Radikale brauchen dafür 40 %. Im Krieg wird nicht gewählt. Der Spieler führt sein Land auch nach einer
  verlorenen Wahl weiter, nur die Regierung wechselt.
- **Umstürze** sind möglich, wenn die Zufriedenheit unter eine Grenze fällt (400 ohne freie Wahlen, 250 in einer Demokratie), und werden mit jedem Punkt
  darunter wahrscheinlicher. Unterdrückung macht sie seltener, kostet aber Zufriedenheit.
- **Wer regiert, verändert das Land:** Jede Bewegung hat kleine Vor- und Nachteile, dieselben Größen wie bei der Forschung. Radikale Regierungen verstehen
  sich untereinander und misstrauen den anderen. Ein Machtwechsel ändert auch, wie angriffslustig der Computer ist. Wird ein Land deutlich friedlicher,
  gibt es seine geschichtlichen Kriegsziele auf. Wird es angriffslustiger, rüstet es erst drei Jahre auf, bevor es jemanden überfällt.
- **Geschichtliche Machtwechsel sind Ereignisse** mit Datum, Bedingungen und einer Wahl für den Spieler, etwa in Deutschland, Österreich, Griechenland und
  Spanien.
- **Werte, Bewegungen und Startlage stehen im Szenario** (`politics`). Ohne diesen Block gibt es keine Innenpolitik. Länder werden im Code nicht genannt.
- **Die KI** nutzt dieselben Befehle wie der Spieler.

## Startlage 1933

Regierungen, Wahltermine und Stimmenanteile folgen für Deutschland, Frankreich, Großbritannien, die USA und weitere Demokratien den letzten Wahlen. Mehrere
kleine Parteien sind zu einer Bewegung zusammengefasst. Für Länder ohne freie Wahl sind die Anteile Schätzungen, ebenso die Zufriedenheit überall.

## Alternativen

- Eigene Parteien je Land: genauer, aber die Welt hätte Hunderte Einträge und keine gemeinsame Stimmung.
- Koalitionen: realistischer, für den Spieler aber schwer zu überblicken. Später möglich.
- Umstürze nur als Ereignisse: könnten nicht aus der Lage des Landes entstehen.

## Folgen

- Die ersten Jahre laufen etwas anders als in M16, weil Zufriedenheit und Regierung die Leistung der Fabriken ändern.
- Ältere Spielstände laufen weiter. Sie beginnen mit der Lage, die die geschichtlichen Machtwechsel bis zu ihrem Datum gebracht hätten.
