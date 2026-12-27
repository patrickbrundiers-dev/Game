# 0017: Wirtschaft mit Gütern, Handel und Fabrikbau

Status: Angenommen mit M5, 27.12.2026. Flottenstärke und Seeblockade ersetzt durch [ADR 0018](0018-naval.md). Ersetzt aus [ADR 0014](0014-production-and-supply.md) die Teile zu Produktion und Gütern.
Die Regeln zur Versorgung gelten weiter.

## Entscheidung

- **Güter stehen im Szenario**, nicht im Code. Rohstoffe haben einen Preis und werden gefördert und gehandelt. Andere Güter
  entstehen aus Arbeit und Vorprodukten. Fehlt ein Gut, stellen die Fabriken es bis hinab zum Rohstoff selbst her, ohne dass
  der Spieler Fertigungslinien verwaltet. Gezählt wird in ganzen Tausendsteln, damit der Verlauf überall gleich bleibt.
- **Kosten** einer Division sind Aufstellung und Ausrüstung. Der Unterhalt kostet je Tag ein Sechstausendstel davon. Panzer
  brauchen zusätzlich täglich Erdöl. Fehlt es, kämpfen sie mit halber Kraft.
- **Ausrichtung:** Frieden, Aufrüstung und Kriegswirtschaft geben dem Staat 25, 50 oder 80 % der Fabriken und 15, 30 oder 80
  Rekruten je 1000 Einwohner. Ein Wechsel ist alle 90 Tage möglich. Kriegswirtschaft gibt es nur im Krieg, dann sofort.
- **Haushalt:** Die übrigen Fabriken und ungenutzte Arbeit bringen Steuern. Ausgaben sind Sold und Einfuhren. Ist der Sold
  nicht gedeckt, entstehen keine neuen Divisionen.
- **Handel** läuft täglich und selbsttätig zu festen Preisen. Verkauft wird, was über einen Vorrat für 60 Tage hinausgeht. Der
  Spieler kann Einkauf und Verkauf je Rohstoff verbieten. Handel braucht eine gemeinsame Grenze oder Küsten auf beiden Seiten.
  Feinde und die Feinde von Verbündeten sind ausgeschlossen, und die stärkere feindliche Flotte sperrt den Seeweg. Die Flotte
  ist vorerst eine Zahl je Land.
- **Fabriken** entstehen in eigenen, nicht besetzten Provinzen, höchstens doppelt so viele wie zu Beginn plus zwei. Stehen
  Divisionen und Fabriken an, teilt ein einstellbarer Anteil die Arbeit.
- **Reihenfolge am Tag:** Förderung, Handel, Unterhalt, Auffrischung, Divisionen und Fabriken, Vorräte, Steuern.
- **Kapitulation:** Lager und Kasse gehen an den Sieger.
- **KI:** Sie rüstet auf, wenn sie in den nächsten vier Jahren Kriegsziele hat oder einem Nachbarn weit unterlegen ist, sonst
  bleibt sie im Frieden und baut Fabriken.
- **Kämpfe** verursachen je Stunde 40 % weniger Verluste und dauern dadurch länger.

## Alternativen

- Fertigungslinien mit Zuteilung einzelner Fabriken: mehr Kontrolle, aber viel Kleinarbeit und eine schwache KI.
- Freie Preise nach Angebot und Nachfrage: schwer abzustimmen. Kann später auf denselben Daten aufbauen.
- Handelsverträge zwischen Ländern: sinnvoll zusammen mit dem Ausbau der Diplomatie.

## Folgen

- Eine Seeblockade wirkt ganz oder gar nicht und ohne Schiffe auf der Karte. Das ändert sich mit Flotten und Seetransport.
- Nahrung, Kautschuk, Strom und seltene Metalle fehlen. Weitere Güter brauchen nur Daten, keinen neuen Code.
- Reiche Länder im Frieden häufen Geld an, weil es außer Einfuhren und Sold keine Ausgaben gibt.
