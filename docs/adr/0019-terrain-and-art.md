# 0019: Geländekarte und Bilder der Oberfläche

Status: Vorgeschlagen, 27.12.2026. Ergänzt [ADR 0009](0009-map-geometry-and-rendering.md).

## Entscheidung

- **Gelände:** Relief, Wälder, Wüsten, Schnee, Flüsse und Meerestiefe sind in zwei fertigen Bildern gemalt, eins für die Welt und ein
  feineres für Europa. Skripte in `build/art` erzeugen sie aus freien Daten. Das Spiel berechnet kein Gelände selbst.
- **Provinzen** bleiben Flächen aus Dreiecken. Ein Shader legt das Gelände darauf und mischt die Farbe des Landes dazu, an Grenzen und
  Küsten kräftig, im Landesinneren schwach.
- **Nähe zur Grenze:** `BorderGlow` (Application) malt die Provinzen einmal in ein Raster mit 4096 Spalten und berechnet daraus den
  Abstand zur nächsten Grenze. Wechselt eine Provinz den Besitzer, rechnet das Spiel im Hintergrund neu. Es wartet nie darauf.
- **Truppenmarken** eines Landes, die sich verdecken würden, werden zu einer mit Anzahl zusammengefasst (`CounterClusters`). Marken auf See,
  im Kampf und beim Heranzoomen auch eigene Divisionen auf dem Marsch bleiben einzeln.
- **Rahmen, Flaggen, Symbole, Flächen und Logo** sind eigene Bilder, die Skripte aus Code zeichnen. Schriften: Oswald und Barlow Condensed.
- **Übersichtskarte:** zeigt dieselbe Karte noch einmal klein, ohne Linien, und wird nur nach Änderungen neu gezeichnet.
- **Flagge Deutschlands** ist vorerst Schwarz-Weiß-Rot. Verfassungsfeindliche Symbole kommen nicht ins Spiel.

## Alternativen

- Gelände zur Laufzeit in 3D: aufwendiger, langsamer auf schwacher Grafik und ohne Gewinn bei einer Karte von oben.
- Abstand zur Grenze im Shader: braucht viele Zugriffe je Bildpunkt und wäre auf eingebauter Grafik langsam.
- Fertige Bildpakete aus dem Netz: Lizenz und Stil passen selten zusammen.

## Folgen

- Die Bilder vergrößern das Repository um rund 11 MB und die Grafikdaten im Speicher um rund 65 MB.
- Ändern sich Küsten oder Seen der Karte, müssen die Geländebilder neu gemalt werden. Ein Wechsel der Besitzer braucht das nicht.
- Außerhalb Europas ist das Gelände gröber und wirkt bei starkem Zoom weich.
