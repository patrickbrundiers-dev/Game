# 0009: Koordinaten, Projektion und Darstellung der Karte

Status: Angenommen, 27.12.2026 (Freigabe von M1)

## Entscheidung

- **Koordinaten:** Länge und Breite (WGS 84) als ganze Zahlen in Zehntausendstel Grad, etwa 11 m. Ganze Zahlen machen die
  Klickprüfung exakt und lassen Nachbarn genau dieselben Punkte teilen.
- **Projektion:** Miller-Zylinderprojektion. Sie zeigt die ganze Welt, verzerrt den Norden weniger als Mercator und lässt
  sich geschlossen umkehren, was für Klicks nötig ist. Flächenangaben werden auf der Kugel berechnet, nicht aus der Projektion.
- **Auswahl:** Raster mit 1° großen Feldern, danach exakter Test gegen die wenigen Polygone im Feld.
- **Darstellung:** Jede Ebene ist ein einziges Mesh. Linien sind Vierecke, deren Breite ein Shader in Bildpunkten hält.

## Alternativen

- Ein Knoten je Provinz (`Polygon2D`): einfach, aber Hunderte Knoten und Zeichenaufrufe.
- Provinz-ID als Farbe in einer großen Textur: schnelle Auswahl, aber unscharf bei hohem Zoom und viel Grafikspeicher.
- Mercator: vertrauter, vergrößert aber Sowjetunion, Kanada und Grönland stark.

## Folgen

- Wechselt eine Provinz den Besitzer, müssen Flächen und Grenzen neu aufgebaut werden. Für einzelne Wechsel genügt das,
  bei laufenden Kriegen ist es zu messen.
- Die Karte endet bei 180° und lässt sich nicht endlos nach Osten oder Westen schieben.
