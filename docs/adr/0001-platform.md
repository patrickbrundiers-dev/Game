# 0001: .NET 10 LTS und Godot 4.8

Status: Angenommen, 27.12.2026 (Freigabe von M0)

## Kontext

Vorgegeben sind Godot 4 .NET, C# und Windows x64. Offen waren die Versionen.
Godot 4.8 verlangt mindestens das .NET 10 SDK. .NET 11 ist seit November 2026 verfügbar.

## Entscheidung

- .NET 10 (LTS), festgelegt in `global.json`.
- Godot 4.8-stable, festgelegt im Client-Projekt und in der CI mit Prüfsumme.

## Alternativen

- .NET 11: Laut [Microsoft](https://dotnet.microsoft.com/platform/support/policy/dotnet-core) endet der Support am selben Tag
  wie bei .NET 10 (14.11.2028). Es bringt also keine längere Laufzeit, aber eine zusätzliche Unbekannte mit Godot.
- Godot 4.7: Älter, ohne Vorteil für ein neues Projekt.

## Folgen

- Godot 4.8 ist erst wenige Wochen alt. Fehlerkorrekturen (4.8.x) sollten zeitnah übernommen werden.
- Vor November 2028 steht ein Wechsel der .NET-Version an.
