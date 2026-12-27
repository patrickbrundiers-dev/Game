# Roadmap

Nach jedem Meilenstein folgt ein Bericht, danach wird auf die Freigabe des Auftraggebers gewartet.
Details: [Implementierungsplan](docs/implementation-plan.md).

| Meilenstein | Ziel | Status |
| --- | --- | --- |
| M0 | Technisches Fundament | Freigegeben, [Bericht](docs/reports/M0.md) |
| M1 | Weltkarte 1936, Europa im Detail: anzeigen, zoomen, Länder und Provinzen auswählen | Freigegeben, [Bericht](docs/reports/M1.md) |
| M2 | Echtzeit mit Pause, Divisionen bewegen, speichern und laden | Freigegeben, [Bericht](docs/reports/M2.md) |
| M3 | Erster Prototyp: einfacher Krieg, Armeegruppen, einfache KI, erste Produktion und Versorgung | Freigegeben, [Bericht](docs/reports/M3.md) |
| M4 | Bündnisse, Garantien, Verträge, Frieden und Kriegsziele | Freigegeben, [Bericht](docs/reports/M4.md) |
| M5 | Wirtschaft: Rohstoffe, Güter, Haushalt, Handel und Fabrikbau | Freigegeben, [Bericht](docs/reports/M5.md) |
| M6 | Seegebiete, Flotten, Truppentransport, Landungen und Seeblockade | Freigegeben, [Bericht](docs/reports/M6.md) |
| M7 | Neue Optik: Geländekarte, Truppenmarken, Oberfläche | Wartet auf Freigabe, [Bericht](docs/reports/M7.md) |
| M8 | Start am 1. Februar 1933 statt 1936 | Geplant, beginnt nach der Freigabe von M7 |

## Ziel des ersten Prototyps (Ende M3)

- Realistische Karte Europas (M1)
- Deutschland, Frankreich, Polen, Großbritannien und Sowjetunion
- Historischer Start 1936
- Echtzeit mit Pause (M2)
- Divisionen bewegen (M2)
- Einfacher Krieg mit Kämpfen, Eroberung und Kapitulation (M3)
- Erste Armeegruppen erstellen (M3)
- Einfache KI für Länder (M3)
- Erste Produktions- und Versorgungsberechnung (M3)
- Spielstand speichern und laden (M2)

## Abnahmekriterien M0

- [x] Alle Projekte lassen sich bauen
- [x] Abhängigkeiten sind dokumentiert
- [x] Testprojekte funktionieren
- [x] Godot-Projekt startet
- [x] Simulationsengine ist unabhängig von Godot
- [x] SQLite lässt sich initialisieren
- [x] CI-Build ist eingerichtet
- [x] Dokumentation ist vollständig

## Abnahmekriterien M1

- [x] Weltkarte wird angezeigt
- [x] Ländergrenzen von 1936 und stabile Länder-IDs
- [x] Europa besitzt detaillierte Provinzen
- [x] Länder und Provinzen sind auswählbar
- [x] Zoomen und Verschieben funktionieren
- [x] Länderinformationen stammen aus dem Weltmodell
- [x] Kartenimport ist reproduzierbar, Geometrie wird geprüft
- [x] Messwerte sind dokumentiert, der Aufwand steigt bei hohem Zoom nicht
- [ ] Bildrate auf einem echten Windows-PC mit Grafikkarte geprüft

## Abnahmekriterien M2

- [x] Spieltakt ist unabhängig von der Bildrate
- [x] Pause und Geschwindigkeitsstufen
- [x] Divisionen marschieren auf dem kürzesten Weg, Befehle sind änderbar und abbrechbar
- [x] Gleicher Start und gleiche Befehle ergeben denselben Verlauf, auch nach Speichern und Laden
- [x] Beschädigte Spielstände werden gemeldet, ältere bleiben bei Fehlern erhalten
- [x] Exportierte Windows-Version speichert und lädt in der CI

## Abnahmekriterien M3

- [x] Krieg erklären, kämpfen, Provinzen erobern, Länder zur Kapitulation bringen
- [x] Armeegruppen halten eine Front oder greifen ein Land an
- [x] Fabriken bilden neue Divisionen und füllen Verluste auf
- [x] Versorgung hängt von der Entfernung über eigenes Gebiet ab
- [x] Alle übrigen Länder werden von der KI geführt, mit denselben Befehlen wie der Spieler
- [x] Gleiche Befehle ergeben denselben Verlauf, auch mitten im Krieg nach Speichern und Laden
- [x] Spielstände aus M2 lassen sich weiter laden
- [x] Exportierte Windows-Version erklärt in der CI Krieg, speichert und lädt
- [ ] Auf einem echten Windows-PC gespielt

## Abnahmekriterien M4

- [x] Verbündete und Garanten treten in den Krieg ein, wenn ein Land angegriffen wird
- [x] Truppen und Nachschub nutzen das Gebiet von Verbündeten
- [x] Spieler und KI schließen und kündigen Verträge und machen Frieden, mit denselben Befehlen
- [x] Verträge und Kriegsziele stehen im Szenario
- [x] Angriff auf Polen im September 1939 führt zum Kriegseintritt Frankreichs und Großbritanniens
- [x] Spielstände aus M2 und M3 lassen sich weiter laden

## Abnahmekriterien M5

- [x] Güter, Rohstoffe, Einwohner und Kosten stehen im Szenario
- [x] Divisionen und Fabriken brauchen Arbeit und Material, Mangel bremst die Produktion
- [x] Haushalt, Handel und Seeblockade
- [x] Spieler und KI bauen Fabriken, handeln und stellen die Wirtschaft um, mit denselben Befehlen
- [x] Aufrüstung und Eroberungen laufen langsamer als in M4
- [x] Spielstände aus M2 bis M4 lassen sich weiter laden

## Abnahmekriterien M6

- [x] Seegebiete, Häfen, Meerengen und Geschwader stehen im Szenario
- [x] Truppen erreichen Inseln und andere Erdteile über See und landen an feindlichen Küsten
- [x] Flotten kämpfen, sperren Seegebiete und schützen Transporte
- [x] Handel und Nachschub nutzen die Seewege, die stärkere Flotte unterbricht sie
- [x] Spieler und KI führen Flotten und Landungen mit denselben Befehlen
- [x] Spielstände aus älteren Meilensteinen lassen sich weiter laden

## Danach

Erste Veröffentlichung ist der Zeitraum 1936 bis 1945, die Zeit bis 2026 folgt später. Nach dem Prototyp werden die Systeme
in dieser Reihenfolge ausgebaut: Wirtschaft, Militär und Logistik, KI, Politik, Forschung und Ereignissen. Die Bündnisse aus M4 wurden vorgezogen.
Darauf folgt eine kleine, vollständige Kampagne, die externe Tester spielen. Erst wenn sie überzeugt, kommen weitere Inhalte
dazu. Der Prototyp nimmt von jedem System eine einfache Fassung vorweg.

## Abnahmekriterien M7

- [x] Gelände, Truppenmarken und Oberfläche entsprechen den freigegebenen Entwürfen
- [x] Alle bisherigen Funktionen sind weiter erreichbar
- [x] Lesbar in Fenstern von 1280 × 720 bis 1920 × 1080
- [x] Herkunft und Lizenz aller Bilder und Schriften sind eingetragen, vorgeschriebene Nennungen stehen im Spiel
- [x] Exportierte Windows-Version startet in der CI
- [ ] Bildrate auf einem echten Windows-PC mit Grafikkarte geprüft
