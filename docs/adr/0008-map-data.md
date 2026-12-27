# 0008: Kartendaten aus Natural Earth mit eigener Zuordnung für 1936

Status: Angenommen, 27.12.2026 (Freigabe von M1)

## Kontext

Gebraucht wird eine Weltkarte mit den Grenzen vom 01.01.1936. Die Daten müssen in einem kommerziellen Spiel und in einem
öffentlichen Repository verwendbar sein.

## Entscheidung

- Grundlage sind die heutigen Verwaltungsgebiete und Seen von Natural Earth 1:10m (gemeinfrei), feste Version mit Prüfsumme.
- Eine von Hand geschriebene Datei ordnet jedes Gebiet einem Land von 1936 zu. Wo eine Grenze von 1936 durch ein heutiges
  Gebiet läuft, teilt eine selbst gezeichnete Schnittlinie das Gebiet.
- MapTools baut daraus `world-1936.json`. Die Datei liegt fertig im Repository, obwohl sie erzeugt ist: Das Spiel lässt sich
  so ohne Netzwerk und ohne 40 MB Quelldaten bauen. Gleiche Eingaben ergeben dieselbe Datei.
- NetTopologySuite (BSD-3-Clause) übernimmt die Geometrie und wird nur in MapTools verwendet, nicht im Spiel.

## Alternativen

- historical-basemaps: GPL-3.0, für ein kommerzielles Spiel nicht ohne rechtliche Prüfung nutzbar.
- CShapes 2.0: nur Staatsgrenzen, keine Provinzen, und die Nutzungsbedingungen sind nicht geprüft.
- Alles selbst zeichnen: nicht leistbar.

## Folgen

- Innere Provinzgrenzen sind oft heutige Verwaltungsgrenzen, siehe [Kartendaten](../map-data.md#bekannte-vereinfachungen).
- Weitere Startjahre brauchen nur eine weitere Zuordnung.
