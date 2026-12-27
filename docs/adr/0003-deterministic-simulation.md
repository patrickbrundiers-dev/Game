# 0003: Deterministische Simulation mit Stunden-Ticks

Status: Angenommen, 27.12.2026 (Freigabe von M0)

## Kontext

Gleicher Ausgangszustand und gleiche Befehle sollen immer dasselbe Ergebnis liefern. Das macht Fehler nachstellbar
und Spielstände überprüfbar.

## Entscheidung

- Ein Tick ist eine Spielstunde. Spielzeit ist eine ganze Zahl (`GameTime`), das Datum wird daraus berechnet.
- `SimulationEngine` ruft alle Systeme in fester Reihenfolge auf und endet spätestens am 31.12.2026, 23 Uhr.
- Echtzeit, Pause und Geschwindigkeit gehören in `Application`. Die Simulation bekommt nur eine Anzahl Ticks.
- Systemzeit, `System.Random` und zufällige GUIDs sind in der Simulation gesperrt.
- Ein eigener Zufallsgenerator mit speicherbarem Zustand kommt, sobald ein System Zufall braucht.
- Zustandsrelevante Werte werden bevorzugt ganzzahlig gerechnet, und Sammlungen werden nur in definierter Reihenfolge durchlaufen.

## Alternativen

- Tages-Ticks: weniger Rechenaufwand, aber zu grob für direkt gesteuerte Divisionen.
- Variable Zeitschritte: Ergebnisse hingen von der Bildrate ab.

## Folgen

- 90 Jahre sind 797.711 Ticks. Aufwendige Systeme wie die Wirtschaft sollten seltener als stündlich rechnen.
- Ob eine Stunde für flüssige Einheitenbewegung reicht, zeigt M2. Die Darstellung kann zwischen Ticks interpolieren.
