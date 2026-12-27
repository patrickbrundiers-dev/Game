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

## M1: Europakarte 1936

1. Kartenquelle und Lizenz festlegen, siehe unten
2. ID-Typen, Länder- und Provinzmodell, Weltzustand
3. MapTools: Kartendaten prüfen, vereinfachen und in die Stammdatenbank importieren
4. Räumlicher Index für die Auswahl per Mausklick
5. Darstellung, Zoom, Verschieben, Auswahl, Länderinformationen
6. Benchmarks mit realistischer Provinzzahl, Zielwert vorab festlegen

Annahme: Die fünf genannten Länder werden spielbar, die übrigen Länder Europas erscheinen als neutrale Gebiete.

### Kartendaten

| Quelle | Lizenz | Einschätzung |
| --- | --- | --- |
| [Natural Earth](https://www.naturalearthdata.com/about/) | Gemeinfrei | Geeignet für Küsten, Flüsse und heutige Verwaltungsgrenzen. Enthält keine Grenzen von 1936. |
| [historical-basemaps](https://github.com/aourednik/historical-basemaps) | GPL-3.0 | Nicht ohne rechtliche Prüfung verwenden. |
| CShapes 2.0 | Noch nicht geprüft | Historische Staatsgrenzen ab 1886. Lizenz vor jeder Nutzung klären. |

Empfehlung: Natural Earth als Grundlage und die Grenzen von 1936 selbst aus historischen Quellen nachzeichnen.
Das ist der größte Einzelaufwand in M1.

## M2: Zeit, Bewegung, Spielstand

1. Befehle und Event-System
2. Echtzeit mit Pause und Geschwindigkeitsstufen in `Application`
3. Divisionen, Wegfindung, Bewegung
4. Spielstand speichern und laden, Sicherung vor Migrationen
5. Determinismustest über Speichern und Laden hinweg

## M3: Erster Prototyp

1. Armeegruppen erstellen und gemeinsam bewegen
2. Erste Produktionsberechnung
3. Erste Versorgungsberechnung
4. Einfache KI, die dieselben Befehle wie der Spieler verwendet
5. Szenario 1936 mit den fünf Ländern abstimmen
