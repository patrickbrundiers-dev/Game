# 0030: Kolonien und abhängige Staaten

Status: Angenommen mit M18, 28.12.2026. Ergänzt [ADR 0016](0016-diplomacy.md), [ADR 0022](0022-world-order.md) und [ADR 0026](0026-peace-conference.md).

## Entscheidung

- **Eine Kolonie ist ein Land, das es noch nicht gibt.** Alle 73 möglichen neuen Länder stehen mit Name, Hauptstadt, Farbe, Parteien und Heimatprovinzen im
  Szenario (`colonies`). Bis zur Gründung gehören ihre Provinzen der Kolonialmacht und zählen als deren Heimat. Danach sind sie die Heimat des neuen Landes.
- **Der Ruf nach Unabhängigkeit** nutzt die vorhandene Unruhe von 0 bis 1000. Er wächst zwischen zwei Daten aus dem Szenario: dem Beginn der Bewegung und
  dem geschichtlichen Jahr der Unabhängigkeit. Krise und Krieg der Kolonialmacht beschleunigen ihn um je 15 %, Truppen bremsen ihn um bis zur Hälfte, eine
  Diktatur um 25 %.
- **Freiheit:** Ab 900 Punkten lassen Demokratien des Computers eine Kolonie gehen, bei 1000 macht sie sich selbst frei. Beides erst ab 1946, dem Jahr der
  neuen Weltordnung aus ADR 0022. Der Spieler kann jede Kolonie jederzeit freigeben.
- **Ein abhängiger Staat** ist Verbündeter eines anderen Landes, zahlt ihm bis zu 25 % seiner Steuern, folgt ihm in jeden Krieg und hat keine eigene
  Außenpolitik. Seine Selbstständigkeit reicht von 0 bis 1000 und wächst jeden Monat, schneller nach 1946 und wenn das andere Land schwach ist, langsamer mit
  dessen Truppen im Land. Bei 1000 ist er frei, ab 500 kann er sich lossagen.
- **Abhängig wird ein Land** durch das Szenario, durch einen Friedensschluss oder wenn der Besitzer eine Kolonie oder ein erobertes Land so entlässt.
  Verkettungen gibt es nicht: Wer selbst abhängig ist, hat keine abhängigen Länder.
- **Der Computer** nutzt dieselben Befehle wie der Spieler: `ReleaseCountry`, `ReleaseSubject`, `BreakFree` und `SettlePeace` mit `AsSubject`.

## Startlage 1933

Mandschukuo (Japan), Mongolei und Tannu-Tuwa (Sowjetunion), Ägypten, Bhutan sowie Maskat und Oman (Großbritannien). Die Dominions bleiben unabhängige
Verbündete, weil sie seit dem Statut von Westminster 1931 selbst entscheiden. Indien und Pakistan, Israel und Palästina haben die Grenzen, die sich
aus den Provinzen für die spätere Teilung ergeben, Pakistan mit Ostbengalen, Israel und Palästina nach dem Teilungsplan der Vereinten Nationen.

## Alternativen

- Kolonien als eigene Länder schon 1933: Sie hätten Regierung, Heer und Wirtschaft, die es so nicht gab, und jeder Spieltag hätte fast doppelt so viele Länder.
- Feste Daten als Ereignisse: genauer, aber der Verlauf des Spiels hätte keinen Einfluss.
- Mehrere Stufen der Abhängigkeit mit eigenen Regeln: schwerer zu überblicken als eine Zahl.

## Folgen

- Nach 1960 gibt es rund 135 statt 78 Länder. Das Verhältnis aller zu allen wurde deshalb sparsamer berechnet.
- Alte Spielstände bekommen die Kolonien und, falls beide Länder in Frieden leben, die abhängigen Staaten des Szenarios.
- Bürgerkriege, Teilungen und Zusammenschlüsse gibt es nicht. Korea und Vietnam entstehen ungeteilt, Bangladesch bleibt Teil Pakistans.
