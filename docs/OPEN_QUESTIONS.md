# Offene Fragen

Jede größere Entscheidung wird mit Optionen und Empfehlung vorgelegt und als ADR festgehalten.

## Geklärt

| Frage | Antwort |
| --- | --- |
| Godot- und .NET-Version | [ADR 0001](adr/0001-platform.md) |
| Projektion, Laufzeitgeometrie | [ADR 0009](adr/0009-map-geometry-and-rendering.md) |
| Datenquelle für die Karte und die Grenzen von 1936 | [ADR 0008](adr/0008-map-data.md) |
| Windows-Export | [ADR 0006](adr/0006-testing-and-ci.md). Ein Installer folgt vor der ersten Veröffentlichung. |
| Grundtakt der Simulation, Determinismus | [ADR 0003](adr/0003-deterministic-simulation.md) |
| Reihenfolge nach der Karte | Zuerst der kleine Prototyp, danach Wirtschaft, Militär und KI im Ausbau |

## Vor M2 (Zeit, Bewegung, Spielstand)

| Frage | Vorschlag |
| --- | --- |
| Zielauflösung und Mindesthardware | 1920 × 1080, 60 Bilder je Sekunde auf einem Bürorechner mit eingebauter Grafik; Messung auf dem PC des Auftraggebers |
| Bewegung zwischen Provinzen | Über gemeinsame Grenzen, Dauer nach Entfernung und Gelände |
| Größe der Provinzen außerhalb Europas | Zunächst grob, Verfeinerung bei Bedarf |

## Vor M3 (Armeegruppen, KI, Produktion, Versorgung)

- Maßstab und Aufbau einer Division
- Welche Güter die erste Produktion kennt
- Wie weit Versorgung von der Hauptstadt reicht
- Rechenzeit der KI je Spieltag

## Später

- Bevölkerungs- und Wirtschaftsmodell, Takt der einzelnen Systeme
- Kampfauflösung und Nachschub in der ausgebauten Fassung
- Kampagnenziele, Sieg und Niederlage, Schwierigkeitsgrade
- Balancing, externe Testgruppe, Sprachen
- Lizenz des Repositorys: Es ist öffentlich und hat keine Lizenzdatei.
