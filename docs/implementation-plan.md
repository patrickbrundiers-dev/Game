# Implementierungsplan

## Abgrenzung von M0

M0 umfasst genau, was seine Abnahmekriterien verlangen. Die übrigen Punkte aus „Schritt 3 – Technisches Fundament“
entstehen dort, wo sie zum ersten Mal gebraucht werden. So wird kein Modell auf Verdacht gebaut:

| Punkt aus Schritt 3 | Meilenstein |
| --- | --- |
| Simulationszeit, SQLite-Persistenz, Logging | M0 |
| Zentrales Weltmodell, stabile IDs, Länder- und Provinzmodell, Datenimport | M1 |
| Event-System, Savegame-Grundstruktur | M2 |

## M0: Fundament

1. Repository analysieren
2. Architektur, ADRs und Pläne schreiben
3. Sechs Module und sieben Testprojekte anlegen, Grenzen erzwingen
4. Spielzeit und Tick-Ablauf
5. SQLite mit Migrationen
6. Godot-Startbild
7. CI mit Windows-Export

## M1: Weltkarte 1936, Europa im Detail

1. Kartenquelle und Lizenz festlegen: [ADR 0008](adr/0008-map-data.md)
2. ID-Typen, Länder- und Provinzmodell, Weltzustand
3. MapTools: Gebiete zuordnen, teilen, bereinigen, vereinfachen und prüfen, siehe [Kartendaten](map-data.md)
4. Import in SQLite
5. Räumlicher Index für die Auswahl per Mausklick
6. Darstellung, Zoom, Verschieben, Auswahl, Länderinformationen
7. Benchmarks mit realistischer Provinzzahl

Die fünf Länder des Prototyps sind als spielbar markiert. Alle übrigen Länder sind vollständig im Datenmodell.

## M2: Zeit, Bewegung, Spielstand

1. Befehle und Event-System
2. Echtzeit mit Pause und Geschwindigkeitsstufen in `Application`
3. Divisionen, Wegfindung, Bewegung, siehe [ADR 0011](adr/0011-commands-events-movement.md)
4. Spielstand speichern und laden, siehe [ADR 0012](adr/0012-save-games.md)
5. Determinismustest über Speichern und Laden hinweg

## M3: Erster Prototyp

0. Krieg, Kämpfe, Eroberung und Kapitulation (mit der Freigabe von M2 ergänzt)
1. Armeegruppen erstellen und gemeinsam bewegen
2. Erste Produktionsberechnung
3. Erste Versorgungsberechnung
4. Einfache KI, die dieselben Befehle wie der Spieler verwendet
5. Szenario 1936 mit den fünf Ländern abstimmen

## M4: Bündnisse und Diplomatie

1. Verträge, Verteidigungsfall, Durchmarsch, Frieden
2. Verträge und Kriegsziele im Szenario, KI nutzt sie
3. Verhandlungen in der Oberfläche
