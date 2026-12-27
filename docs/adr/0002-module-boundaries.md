# 0002: Sechs Module mit erzwungenen Grenzen

Status: Angenommen, 27.12.2026 (Freigabe von M0)

## Kontext

Die sechs Projekte sind vorgegeben. Spielregeln dürfen nicht in die Oberfläche geraten, und die Simulation muss ohne Godot laufen.

## Entscheidung

Abhängigkeiten zeigen nach innen, siehe [Architektur](../architecture.md). `Application` definiert Schnittstellen wie
`IDatabaseInitializer`, `Infrastructure` setzt sie um. Der Client fügt alles zusammen, sieht die Simulation aber nicht.
Compiler-Einstellung und Architekturtests erzwingen das.

## Alternativen

- Nur dokumentieren: Verstöße fielen erst im Review auf.
- Client darf auf die Simulation zugreifen: weniger Übergabeobjekte, aber die Trennung würde schnell aufweichen.

## Folgen

- Der Client braucht für jede Anzeige Daten aus `Application`. Das ist etwas mehr Code.
- Die Karte braucht ab M1 ein schnelles Leseformat für viele Provinzen. Das wird dort gemessen und entschieden.
