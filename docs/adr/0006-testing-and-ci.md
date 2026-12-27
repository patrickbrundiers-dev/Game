# 0006: xUnit v3 und Windows-Nachweis in der CI

Status: Angenommen, 27.12.2026 (Freigabe von M0)

## Kontext

xUnit ist vorgegeben. Zielplattform ist Windows, entwickelt wird auch unter Linux.

## Entscheidung

- xUnit v3 mit der Microsoft Testing Platform, eingestellt in `global.json`.
- GitHub Actions baut und testet unter Linux und Windows.
- Ein weiterer Job exportiert das Spiel unter Windows und startet die fertige EXE mit `--smoke-test`.
- Warnungen sind Fehler, die Formatierung wird geprüft.

## Begründung für den echten Start

Godot 4.8 beendete einen Export mit Exit-Code 0, obwohl der .NET-Teil fehlte. Der Exit-Code allein beweist also nichts.

## Folgen

- Der Smoke-Test läuft ohne Grafikausgabe. Die Darstellung unter Windows muss ein Mensch prüfen.
- Der erste Lauf lädt rund 1,3 GB Godot-Dateien, danach greift der Cache.
