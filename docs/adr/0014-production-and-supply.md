# 0014: Produktion und Versorgung

Status: Angenommen, 27.12.2026. Produktion und Güter ersetzt durch [ADR 0017](0017-economy.md), die Versorgung gilt weiter.

## Entscheidung

- **Ein Gut:** Fabriken leisten Arbeit, gemessen in Fabriktagen. Einzelne Güter und Rohstoffe folgen mit der ausgebauten
  Wirtschaft. Besetzte Fabriken leisten 40 %.
- **Verwendung einmal täglich:** zuerst Unterhalt der Truppen, dann Auffrischung, dann die Warteschlange mit höchstens 20
  Aufträgen. Gibt es Aufträge, erhält die Auffrischung höchstens die Hälfte. Neue Divisionen entstehen in der Hauptstadt.
- **Versorgung** wird aus der Entfernung zu eigenen Industrieprovinzen, zur Hauptstadt und zu Häfen berechnet, nur über
  selbst gehaltenes Gebiet. Bis 300 km ist sie voll, ab 1100 km bei 20 %, abgeschnitten bei 0.
- **Wirkung:** Versorgte Divisionen gewinnen Organisation zurück, im Marsch halb so schnell. Ohne Versorgung verlieren sie
  stündlich Organisation und Stärke.
- **Daten:** Fabriken je Provinz und Werte je Einheitentyp stehen im Szenario, nicht im Code.

## Alternativen

- Lager und Nachschubtransporte: genauer, aber für den Prototyp zu aufwendig. Teil des Ausbaus der Logistik.

## Folgen

- Häfen versorgen auch ohne Flotte. Seeblockaden sind noch nicht möglich.
- Fabriken lassen sich nicht bauen und werden im Krieg nicht beschädigt.
