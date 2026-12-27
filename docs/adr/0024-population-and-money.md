# 0024: Einwohner und Geld

Status: Angenommen mit M12, 27.12.2026. Ergänzt [ADR 0017](0017-economy.md). Ersetzt daraus die feste Obergrenze für Fabriken.

## Entscheidung

- **Einwohner gehören zu Provinzen**, gezählt in Tausendsteln einer Person, damit auch kleine Provinzen gleichmäßig wachsen und der Verlauf
  überall gleich bleibt. Sie ändern sich alle 30 Tage.
- **Wachstum steht im Szenario:** Jede Provinz gehört zu einer Wachstumsregion mit Werten für einzelne Jahre, dazwischen wird gerade
  verbunden. Große Länder haben eine eigene Region, übrige Gebiete teilen sich eine Weltregion. Die Region folgt heutigen Grenzen und bleibt bei
  Eroberungen gleich: Indien wächst wie Indien, auch als Kolonie.
- **Krieg:** Besetzte Provinzen wachsen nicht. Gefallene fehlen in der Region der Hauptstadt, nicht in Kolonien anderer Regionen, höchstens
  ein Zwanzigstel je Monat.
- **Fabriken:** Zur bisherigen Obergrenze kommt Platz im Verhältnis zum Bevölkerungswachstum und für je 5 Millionen neue Einwohner
  mindestens eine Fabrik. Schrumpft die Bevölkerung, sinkt der zusätzliche Platz wieder, gebaute Fabriken bleiben.
- **Ausgaben für das Land:** Jedes Land gibt je 0 bis 100 % seiner Einnahmen für Soziales und Wissenschaft aus. Soziales bringt bis zu 0,3 % mehr
  Wachstum im Jahr, Wissenschaft bis zu 40 % schnellere Forschung. Die Wirkung folgt dem Geld über etwa 90 Tage. Bezahlt wird nur,
  was die Kasse hergibt, nach Einkauf und Sold.
- **KI:** Alle 30 Tage gibt sie mehr aus, wenn die Kasse über den Steuern eines Jahres liegt, und weniger unter einem halben Jahr.
- **Ältere Spielstände** bekommen beim Laden die Einwohner, die nach dem Szenario bis zu ihrem Datum üblich wären.

## Alternativen

- Geburten, Todesfälle und Altersgruppen: genauer, aber viele Daten ohne Quelle vor 1950 und ohne sichtbaren Nutzen.
- Wachstum aus Wohlstand berechnen: schön, aber dann kaum noch nah an der Wirklichkeit.
- Steuersätze: verlangen Zufriedenheit der Bevölkerung, die es noch nicht gibt.

## Folgen

- Mehr Einwohner bedeuten mehr Rekruten und mehr nötige Truppen in besetzten Ländern.
- Kriege, Hungersnöte und Wanderungen der echten Geschichte stecken in den Zahlen ab 1950. Im Spiel kommen eigene Kriege dazu.
- Ab 2150 bleibt die Bevölkerung ohne Zutun gleich. Das ist eine Annahme, keine Vorhersage.
