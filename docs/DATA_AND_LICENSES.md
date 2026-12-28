# Daten und Lizenzen

Register aller fremden Daten, Bibliotheken und Programme. Kein Eintrag, keine Verwendung: Was hier fehlt oder ungeklärt ist,
darf nicht in eine Veröffentlichung.

## Daten

| Datensatz | Anbieter und Version | Lizenz | Abruf | Änderungen | Betroffene Dateien | Kommerzielle Nutzung |
| --- | --- | --- | --- | --- | --- | --- |
| [Admin 1, States and Provinces, 1:10m](https://www.naturalearthdata.com/downloads/10m-cultural-vectors/) | Natural Earth 5.1.2 | [Gemeinfrei](https://www.naturalearthdata.com/about/terms-of-use/), keine Namensnennung nötig | 27.12.2026 | Zusammengefasst, geteilt, bereinigt, vereinfacht | `world-1933.json` | Ja |
| [Lakes, 1:10m](https://www.naturalearthdata.com/downloads/10m-physical-vectors/) | Natural Earth 5.1.2 | Gemeinfrei | 27.12.2026 | Kleine Seen entfernt, vereinfacht | `world-1933.json` | Ja |
| [Natural Earth 2, Bodenbedeckung, 1:10m](https://www.naturalearthdata.com/downloads/10m-raster-data/) | Natural Earth | Gemeinfrei | 27.12.2026 | Umprojiziert, eingefärbt, mit Relief verrechnet, Geländeart je Provinz bestimmt | `Art/terrain/*.webp`, `world-1933.json` | Ja |
| [Rivers, 1:10m](https://www.naturalearthdata.com/downloads/10m-physical-vectors/) | Natural Earth 5.1.2 | Gemeinfrei | 27.12.2026 | Als Linien gemalt, Grenzen an großen Flüssen bestimmt | `Art/terrain/*.webp`, `world-1933.json` (`land`) | Ja |
| [Terrain Tiles](https://registry.opendata.aws/terrain-tiles/) (Höhen und Meerestiefen) | Mapzen/Tilezen, über AWS Open Data | Mehrere Quellen, meist gemeinfrei oder mit [Pflicht zur Nennung](https://github.com/tilezen/joerd/blob/master/docs/attribution.md) | 27.12.2026 | Als Relief gemalt, Geländeart je Provinz bestimmt, Höhenwerte sind nicht enthalten | `Art/terrain/*.webp`, `world-1933.json` | Ja, mit Nennung in `Art/credits.txt` und im Spielmenü |
| [World Population Prospects 2024](https://population.un.org/wpp/), über [wpp2024](https://github.com/PPgp/wpp2024) | Vereinte Nationen, DESA, Population Division | [CC BY 3.0 IGO](https://creativecommons.org/licenses/by/3.0/igo/) | 27.12.2026 | Jährliches Wachstum 1950 bis 2100 auf Jahrzehnte und Regionen zusammengefasst, gerundet | `world-1933.json` (`populationRegions`) | Ja, mit Nennung in `Art/credits.txt` und im Spielmenü |
| [GHCN-Daily](https://registry.opendata.aws/noaa-ghcn/), Jahre 1951, 1957, 1963, 1969 | NOAA, über AWS Open Data | [CC0 1.0](https://registry.opendata.aws/noaa-ghcn/), Nennung erbeten | 27.12.2026 | Tageswerte zu Monatsmitteln, daraus trocken, Schlamm oder Schnee je Provinz | `world-1933.json` (`climate`) | Ja, genannt in `Art/credits.txt` und im Spielmenü |
| Symbole, Rahmen, vereinfachte Flaggen, Logo | Eigene Arbeit | Projekt | | | `Art/units`, `Art/flags`, `Art/ui` | Ja |
| Zuordnung für 1933, Schnittlinien, Seegebiete und Meerengen, Namen, Farben, Aufstellung, Fabriken, Einwohner, Rohstoffe, Verträge, Kriegsziele, Parteien und Regierungen, Kolonien und abhängige Staaten, Spielwerte | Eigene Arbeit | Projekt | | | `world-1933.source.json` | Ja |

## Bestandteile des ausgelieferten Spiels

| Bestandteil | Lizenz | Pflicht |
| --- | --- | --- |
| Godot 4.8 samt Standardschrift Open Sans | MIT, Schrift: SIL OFL 1.1 | Lizenztexte mitliefern |
| .NET 10 Laufzeit, Microsoft.Data.Sqlite, Microsoft.Extensions.Logging | MIT | Lizenztext mitliefern |
| SQLitePCLRaw | Apache-2.0 | Lizenztext mitliefern |
| SQLite | Gemeinfrei | keine |
| Schriften [Oswald](https://github.com/googlefonts/OswaldFont), [Barlow Condensed](https://github.com/jpt/barlow), [Old Standard](https://fonts.google.com/specimen/Old+Standard+TT) und [Playfair Display](https://github.com/googlefonts/Playfair-Display) | SIL OFL 1.1 | Lizenztext wird mitgeliefert (`Art/fonts`) |

Die Lizenztexte der übrigen Bestandteile werden noch nicht mitgeliefert. Das ist vor der ersten Veröffentlichung nachzuholen.

## Nur für die Entwicklung

| Bestandteil | Lizenz | Verwendung |
| --- | --- | --- |
| NetTopologySuite 2.6.0 und GeoJSON4STJ 4.0.0 | BSD-3-Clause | MapTools |
| xUnit v3 | Apache-2.0 | Tests |
| BenchmarkDotNet 0.15.8 | MIT | Benchmarks |
| three.js, Playwright | MIT, Apache-2.0 | Bilder zeichnen (`build/art`) |
| NumPy, SciPy, Pillow | BSD-3-Clause, BSD-3-Clause, MIT-CMU | Gelände malen und bestimmen (`build/art`, `build/map`) |
| Microsoft.CodeAnalysis.BannedApiAnalyzers | MIT | Codeprüfung |

## Geprüft und nicht verwendet

| Quelle | Grund |
| --- | --- |
| historical-basemaps | GPL-3.0 |
| CShapes 2.0 | Nutzungsbedingungen nicht geprüft |
| OpenStreetMap | ODbL mit möglichen Weitergabepflichten, nicht benötigt |

## Regeln

- Inhalte anderer Spiele werden nicht übernommen, auch keine Grafiken, Texte, Daten oder Kürzel.
- Neue Einträge nennen Quelle, Version, Lizenz, Abrufdatum und betroffene Dateien.
