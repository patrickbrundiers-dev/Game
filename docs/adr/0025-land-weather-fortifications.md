# 0025: Gelände, Wetter und Festungen

Status: Angenommen mit M13, 28.12.2026. Ergänzt [ADR 0013](0013-war-and-combat.md), [ADR 0015](0015-army-groups-and-ai.md) und [ADR 0017](0017-economy.md).

## Entscheidung

- **Eine Geländeart je Provinz** steht im Szenario, mit Abzug für Angreifer, weiterem Abzug für Truppen mit Treibstoffbedarf und Dauer des
  Marsches. Es gibt Flachland, Wald, Hügelland, Gebirge, Sumpf, Dschungel, Wüste und Großstadt.
- **Wetter ist ein Jahresgang:** Jede Provinz hat zwölf Buchstaben für trocken, Schlamm oder Schnee. Es gibt keinen Zufall, der Spieler kann planen.
  Schlamm bremst vor allem den Marsch, Schnee vor allem den Angriff und die Erholung.
- **Flüsse gehören zu Grenzen,** nicht zu Provinzen. Wer über einen großen Fluss angreift, verliert 15 %.
- **Festungen** haben Stufen von 0 bis 10 und kosten Angreifer je Stufe 5 %. Sie entstehen in derselben Bauliste wie Fabriken. Bei einer Eroberung
  geht die Hälfte verloren.
- **Abzüge werden addiert,** höchstens 80 %. So bleibt jede Zahl in der Infotafel nachvollziehbar.
- **Wegsuche** rechnet mit der Dauer des Marsches, Versorgung weiter mit Kilometern.
- **KI:** Sie befestigt Grenzen zu stärkeren, angriffslustigen Nachbarn bis Stufe 5. Im Krieg sammelt sie ihr Heer gegen den schwächsten Gegner, wenn
  dort mindestens 75 % der Versorgung ankommen, statt es gleichmäßig zu verteilen. Im Krieg spart sie bei Sozialem und Wissenschaft. Ohne Treibstoff
  stellt sie nichts auf, was ihn braucht.
- **Sold zuerst:** Einfuhren und Ausgaben für das Land lassen den Sold eines Tages in der Kasse.
- **Eroberte Provinzen leisten 60 %** der eigenen, auch nach der Kapitulation. Vorher waren es dann 100 %.

## Herkunft der Daten

Skripte in `build/map` bestimmen Gelände, Flussgrenzen und Boden aus Höhen, Bodenbedeckung, Flüssen und Messungen von Wetterstationen aus vier
Jahren. Die Grenzwerte der Geländearten, fünf Ausnahmen (Ardennen, Pripjetsümpfe, zwei Provinzen der Niederlande), alle Spielwerte und die
Festungen zu Beginn sind eigene Schätzungen.

## Alternativen

- Zufälliges Wetter je Tag: lebendiger, aber schwer zu planen und zu testen.
- Mehrere Geländearten in einer Provinz: genauer, aber in der Infotafel kaum zu erklären.
- Abzüge multiplizieren: kein harter Deckel nötig, aber schwerer nachzurechnen.

## Folgen

- Das Klima folgt Messungen aus 1951 bis 1969 und ändert sich im Spiel nicht, auch nicht bis 2200.
- Ohne Abschnitt `land` im Szenario verhält sich alles wie vorher.
- Große Provinzen mitteln stark: Das Elsass gehört zu einer Provinz, die im Mittel Flachland ist.
