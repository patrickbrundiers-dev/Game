# Architekturentscheidungen

Die ADRs 0001 bis 0024 sind angenommen. 0025 gilt mit der Freigabe von M13.
Eine spätere Änderung bekommt einen neuen ADR, der den alten ersetzt.

| Nr. | Entscheidung |
| --- | --- |
| [0001](0001-platform.md) | .NET 10 LTS und Godot 4.8 |
| [0002](0002-module-boundaries.md) | Sechs Module mit erzwungenen Grenzen |
| [0003](0003-deterministic-simulation.md) | Deterministische Simulation mit Stunden-Ticks |
| [0004](0004-sqlite-migrations.md) | SQLite mit nummerierten SQL-Migrationen |
| [0005](0005-stable-ids.md) | Stabile, sprechende IDs |
| [0006](0006-testing-and-ci.md) | xUnit v3 und Windows-Nachweis in der CI |
| [0007](0007-branching.md) | Branch-Modell |
| [0008](0008-map-data.md) | Kartendaten aus Natural Earth mit eigener Zuordnung für 1936 |
| [0009](0009-map-geometry-and-rendering.md) | Koordinaten, Projektion und Darstellung der Karte |
| [0010](0010-scenario-storage.md) | Szenario als JSON-Datei, zur Laufzeit in SQLite |
| [0011](0011-commands-events-movement.md) | Befehle, Ereignisse und Bewegung |
| [0012](0012-save-games.md) | Spielstände als eigene SQLite-Dateien |
| [0013](0013-war-and-combat.md) | Krieg, Kämpfe und Kapitulation |
| [0014](0014-production-and-supply.md) | Produktion und Versorgung |
| [0015](0015-army-groups-and-ai.md) | Armeegruppen und Computergegner |
| [0016](0016-diplomacy.md) | Bündnisse, Verträge, Frieden und Kriegsziele |
| [0017](0017-economy.md) | Wirtschaft mit Gütern, Handel und Fabrikbau |
| [0018](0018-naval.md) | Seegebiete, Flotten und Seetransport |
| [0019](0019-terrain-and-art.md) | Geländekarte und Bilder der Oberfläche |
| [0020](0020-start-1933.md) | Start im Februar 1933, offenes Ende, geplante Besitzwechsel |
| [0021](0021-research.md) | Forschung, Technologiebaum bis 2200, Modernisierung |
| [0022](0022-world-order.md) | Eigene Ziele der KI ab 1946: Rivalen, Bündnisse, Kriegsgründe, Unruhe |
| [0023](0023-air-force.md) | Luftwaffe: Geschwader, Flugplätze, Aufgaben, Bomben |
| [0024](0024-population-and-money.md) | Einwohner je Provinz, Wachstumsregionen, Ausgaben für Soziales und Wissenschaft |
| [0025](0025-land-weather-fortifications.md) | Gelände, Wetter im Jahresgang, Flüsse, Festungen, Schwerpunkt der KI |
| [0026](0026-peace-conference.md) | Friedenskonferenz, Zahlungen, Abrüstung, Ländervergleich |
| [0027](0027-events-and-news.md) | Ereignisse mit Auswahl als Daten, Zufall mit gespeichertem Zustand, Weltzeitung |
| [0028](0028-debts-and-crises.md) | Schulden am Kapitalmarkt, Zinsen, Staatspleite, Krisen, die über den Handel wandern |
| [0029](0029-domestic-politics.md) | Zufriedenheit mit Gründen, sieben Bewegungen, Wahlen, Umstürze, Wirkung auf KI und Beziehungen |
| [0030](0030-colonies-and-dependent-states.md) | Kolonien als Länder, die es noch nicht gibt, Unabhängigkeit, abhängige Staaten |
| [0031](0031-tactics.md) | Taktiken als eigener Zweig der Forschung, die nur in ihrer Lage wirken |
| [0032](0032-proxy-wars.md) | Hilfe in fremden Kriegen: Geld, Waffen, Freiwillige, Aufstände, Spannung mit der Gegenseite |
| [0033](0033-nuclear-weapons.md) | Atomwaffen: Bau, Einsatz, Gegenschlag, Abschreckung, Verstrahlung, nuklearer Winter |
| [0034](0034-allied-agreements.md) | Absprachen mit Verbündeten: Waffen, gemeinsame Landungen, Bauwünsche, gehaltene und gebrochene Zusagen |
| [0035](0035-united-states-provinces.md) | USA in 48 Provinzen, geteilte Provinzen in alten Spielständen, sehr milde Regierungen |
