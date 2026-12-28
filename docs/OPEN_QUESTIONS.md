# Offene Fragen

Jede größere Entscheidung wird mit Optionen und Empfehlung vorgelegt und als ADR festgehalten.

## Geklärt

| Frage | Antwort |
| --- | --- |
| Godot- und .NET-Version | [ADR 0001](adr/0001-platform.md) |
| Projektion, Laufzeitgeometrie | [ADR 0009](adr/0009-map-geometry-and-rendering.md) |
| Datenquelle für die Karte und die Grenzen von 1933 | [ADR 0008](adr/0008-map-data.md), [ADR 0020](adr/0020-start-1933.md) |
| Windows-Export | [ADR 0006](adr/0006-testing-and-ci.md). Ein Installer folgt vor der ersten Veröffentlichung. |
| Grundtakt der Simulation, Determinismus | [ADR 0003](adr/0003-deterministic-simulation.md) |
| Bewegung, Befehle, Spielstände | [ADR 0011](adr/0011-commands-events-movement.md), [ADR 0012](adr/0012-save-games.md) |
| Krieg, Produktion, Versorgung, Armeegruppen, KI im Prototyp | [ADR 0013](adr/0013-war-and-combat.md), [ADR 0014](adr/0014-production-and-supply.md), [ADR 0015](adr/0015-army-groups-and-ai.md) |
| Bündnisse, Verträge, Frieden, Nähe zur Geschichte | [ADR 0016](adr/0016-diplomacy.md) |
| Güter, Rohstoffe, Bevölkerung, Handel, Bau von Fabriken | [ADR 0017](adr/0017-economy.md) |
| Seetransport, Meerengen, Flotten, Seeblockade | [ADR 0018](adr/0018-naval.md) |
| Startdatum | 1. Februar 1933, kurz nach der Machtübernahme, [ADR 0020](adr/0020-start-1933.md) |
| Enddatum | Offen gelassen, [ADR 0020](adr/0020-start-1933.md) |
| Forschung | Technologiebaum bis ins Jahr 2200 mit Entwicklungen einzelner Länder, [ADR 0021](adr/0021-research.md) |
| Ziele der KI nach dem Zweiten Weltkrieg | Rivalen, Bündnisse, Kriegsgründe und Unruhe, [ADR 0022](adr/0022-world-order.md) |
| Luftwaffe | Geschwader mit Aufgaben, Flugplätzen und eigenem Forschungszweig, [ADR 0023](adr/0023-air-force.md) |
| Einwohner und Geld | Wachstum nach Zahlen der Vereinten Nationen, Ausgaben für Soziales und Wissenschaft, [ADR 0024](adr/0024-population-and-money.md) |
| Gelände, Wetter, Festungen | Eine Geländeart je Provinz, Wetter als fester Jahresgang, Festungen in Stufen, [ADR 0025](adr/0025-land-weather-fortifications.md) |
| Frieden nach einer Kapitulation | Wer besetzt, entscheidet über die Provinzen. Zahlungen und Abrüstung für zehn Jahre, [ADR 0026](adr/0026-peace-conference.md) |
| Darstellung der Karte, Bilder, Schriften | [ADR 0019](adr/0019-terrain-and-art.md) |
| Reihenfolge nach der Karte | Zuerst der kleine Prototyp, danach Wirtschaft, Militär und KI im Ausbau |

## Noch offen aus M2

| Frage | Vorschlag |
| --- | --- |
| Zielauflösung und Mindesthardware | 1920 × 1080, 60 Bilder je Sekunde auf einem Bürorechner mit eingebauter Grafik; Messung auf dem PC des Auftraggebers |
| Größe der Provinzen außerhalb Europas | Zunächst grob, Verfeinerung bei Bedarf |

## Für die Zeit nach dem Prototyp

- Bedingte Verträge, Bitte des Spielers um Hilfe bei eigenen Angriffen
- Wissen tauschen, stehlen oder mit einem Land erobern
- Zufriedenheit, Steuersätze, Wanderung zwischen Ländern
- Teilung und Vereinigung von Staaten, Bürgerkriege, die Nachfolger der Sowjetunion
- U-Boote, Konvois, Schiffsklassen und Hafengrößen
- Flugzeuge auf Trägern, Fallschirmtruppen, Lufttransport, Flugabwehr als eigene Truppe, Atomwaffen
- Aufklärung: Spieler und KI sehen alle Truppen.
- Flaggen: Verfassungsfeindliche Symbole kommen nicht ins Spiel. Deutschland zeigt vorerst Schwarz-Weiß-Rot, das ist noch zu bestätigen. Am 1. Februar 1933 galt amtlich noch Schwarz-Rot-Gold.
- Verlauf nach 1941: Die Sowjetunion greift ohne eigene Kriegsziele Großbritannien, Kanada oder Schweden an, der deutsche Angriff auf sie kommt rund ein Jahr zu spät.
- Maßstab und Aufbau einer Division
- Ereignisse: Die meisten Daten der 1930er und 1940er Jahre stammen aus allgemeinem Wissen, rund zwanzig sind nachgeschlagen. Die Folgen sind geschätzt.
- Schulden und Krisen: Die Schwere der Krise von 1933 folgt für 15 Länder einer Quelle, alle Schulden und die übrigen Krisen sind geschätzt.
- Innenpolitik: Stimmenanteile von acht Wahlen und die Daten der Machtwechsel sind nachgeschlagen, die übrigen Länder und jede Zufriedenheit sind geschätzt. Koalitionen gibt es nicht.

## Später

- Weitere Güter wie Nahrung und Kautschuk, freie Preise, Handelsverträge, Kredite zwischen einzelnen Ländern, Inflation
- Kampfauflösung und Nachschub in der ausgebauten Fassung
- Kampagnenziele, Sieg und Niederlage, Schwierigkeitsgrade
- Balancing, externe Testgruppe, Sprachen
- Lizenz des Repositorys: Es ist öffentlich und hat keine Lizenzdatei.
