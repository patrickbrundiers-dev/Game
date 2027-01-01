# Datenbankschema

Aktuelle Version der Spieldatenbank: **18**, der Spielstände: **19**. Vorgehen: [ADR 0004](adr/0004-sqlite-migrations.md).

## Neue Migration anlegen

1. Datei `src/WorldDominion.Infrastructure/Persistence/Migrations/NNNN_name.sql` mit der nächsten Nummer anlegen.
2. Test für die Übernahme vorhandener Daten schreiben.
3. Dieses Dokument ergänzen.

## Tabellen

| Tabelle | Spalten | Zweck |
| --- | --- | --- |
| `schema_migrations` | `version`, `name`, `checksum`, `applied_at_utc` | Angewendete Migrationen, vom Programm selbst angelegt |
| `metadata` | `key`, `value` | Kennung, Name, Beginn und Prüfsumme des importierten Szenarios |
| `country` | `id`, `name`, `official_name`, `government`, `capital_*`, `color_rgb`, `playable`, `capital_province_id`, `ai_aggression`, `ai_expansion_from_hour`, `economy`, `known_until`, `name_form` | Länder |
| `population_region` | `id`, `name` | Gebiete mit gleichem Wachstum |
| `population_growth` | `region_id`, `year`, `rate` | Neue Einwohner je 100.000 und Jahr |
| `province` | `id`, `name`, `area_km2`, `industry`, `population`, `region_id`, `terrain_id`, `climate`, `fortification`, `formerly` | Provinzen, `climate` mit einem Buchstaben je Monat, `formerly` nennt die Provinz früherer Fassungen, zu der sie gehörte |
| `province_ownership` | `province_id`, `valid_from_hour`, `country_id` | Besitzer ab einer Spielstunde |
| `province_geometry` | `province_id`, `polygons` | Form der Provinz als Binärblock |
| `unit_type` | `id`, `name`, `symbol`, `km_per_day`, `attack`, `defense`, `cost`, `division_name`, `division_short_name`, `soldiers`, `protection`, `technology_id`, `successor_id`, `range_km` | Arten von Divisionen |
| `good` | `position`, `id`, `name`, `price`, `work` | Rohstoffe und hergestellte Güter |
| `good_amount` | `purpose`, `owner_id`, `good_id`, `amount` | Alle Mengen: Vorprodukte, Förderung, Ausrüstung, Tagesbedarf und Material einer Fabrik |
| `division_start` | `id`, `name`, `short_name`, `unit_type_id`, `country_id`, `place_id` | Aufstellung zu Beginn, in einer Provinz oder auf See |
| `sea_zone` | `position`, `id`, `name`, `centre_longitude`, `centre_latitude`, `polygons` | Seegebiete |
| `sea_link` | `from_id`, `to_id` | Benachbarte Seegebiete |
| `sea_coast` | `zone_id`, `province_id` | Provinzen mit Hafen in einem Seegebiet |
| `strait_guard` | `first_id`, `second_id`, `province_id` | Provinzen, die eine Meerenge bewachen |
| `treaty_plan` | `position`, `kind`, `first_id`, `second_id`, `from_hour`, `until_hour` | Verträge mit Beginn und Ende |
| `war_goal` | `position`, `country_id`, `target_id`, `from_hour` | Kriegsziele der KI |
| `world_order` | `id`, `from_hour`, `great_powers` | Ab wann Länder eigene Ziele verfolgen, höchstens eine Zeile |
| `technology` | `position`, `id`, `name`, `text`, `branch`, `year`, `cost`, `is_national` | Technologien nach Jahr sortiert |
| `technology_requirement` | `technology_id`, `position`, `required_id` | Voraussetzungen |
| `technology_effect` | `technology_id`, `position`, `kind`, `units`, `percent` | Wirkungen, ohne `units` für alle Truppen |
| `technology_origin` | `technology_id`, `position`, `country_id`, `year` | Ursprungsländer mit Jahr |
| `country_strength` | `country_id`, `position`, `branch` | Starke Zweige der Forschung |
| `land` | `id`, `river_penalty`, `fortification_levels`, `fortification_penalty`, `fortification_cost` | Regeln für Flüsse und Festungen, höchstens eine Zeile |
| `terrain` | `id`, `name`, `attack_penalty`, `vehicle_penalty`, `march_percent` | Geländearten |
| `weather` | `ground`, `name`, `attack_penalty`, `march_percent`, `recovery_percent` | Wirkung von Schlamm und Schnee |
| `river` | `first_id`, `second_id` | Grenzen an großen Flüssen |
| `finance_rules` | `id`, `base_interest`, `debt_interest`, `crisis_interest`, `credit_percent`, `bankruptcy_percent`, `crisis_loss`, `crisis_chance` | Regeln für Schulden und Krisen, höchstens eine Zeile |
| `finance_start` | `country_id`, `debt_percent`, `crisis` | Schulden und Krise am Start |
| `politics_rules` | `id`, `election_months`, `most_loss`, `unrest_limit`, `democracy_limit` | Regeln der Innenpolitik, höchstens eine Zeile |
| `party` | `id`, `name`, `color_rgb`, `form`, `is_radical`, `aggression`, `usual_support` | Politische Bewegungen |
| `party_effect` | `party_id`, `position`, `kind`, `percent` | Was sich ändert, solange sie regieren |
| `party_trend` | `party_id`, `year`, `percent` | Beliebtheit in der Welt über die Jahre |
| `politics_start` | `country_id`, `form`, `ruling_id`, `satisfaction`, `election_months`, `next_election_hour` | Innenpolitik am Start |
| `politics_start_party` | `country_id`, `party_id`, `support`, `name` | Anhänger und eigene Namen je Land |
| `event_rules` | `id`, `daily_chance`, `decision_days` | Regeln für Ereignisse, höchstens eine Zeile |
| `world_event` | `id`, `title`, `text`, `trigger_kind`, `country_id`, `partner`, `partner_country_id`, `place`, `from_hour`, `until_hour`, `weight`, `pause_years`, `importance` | Ereignisse |
| `event_condition` | `event_id`, `position`, `kind`, `value`, `technology_id` | Bedingungen eines Ereignisses |
| `event_choice` | `event_id`, `position`, `label`, `news`, `weight` | Mögliche Antworten |
| `event_effect` | `event_id`, `choice`, `position`, `kind`, `amount`, `days`, `improves`, `next_id`, `country_id`, `party_id`, `form` | Folgen einer Antwort |
| `colony` | `country_id`, `from_hour`, `until_hour` | Länder, die aus Kolonien entstehen können |
| `colony_province` | `province_id`, `country_id` | Heimatprovinzen der Kolonien |
| `dependency_start` | `subject_id`, `overlord_id`, `autonomy` | Abhängige Staaten zu Beginn, Selbstständigkeit von 0 bis 1000 |
| `lake` | `id`, `polygons` | Große Seen, nur zur Anzeige |

`PRAGMA application_id` ist `0x57444F4D` („WDOM“).

## Verlauf

| Version | Migration | Änderung |
| --- | --- | --- |
| 1 | `0001_initial` | Tabelle `metadata` |
| 2 | `0002_world` | Länder, Provinzen, Besitz, Geometrie und Seen. Vorhandene Daten bleiben unverändert. |
| 3 | `0003_units` | Einheitentypen und Aufstellung. Das Szenario wird beim nächsten Start neu importiert. |
| 4 | `0004_war` | Hauptstadtprovinz, KI-Werte, Fabriken, Kampfwerte und Kosten. Das Szenario wird neu importiert. |
| 5 | `0005_diplomacy` | Verträge und Kriegsziele. Das Szenario wird neu importiert. |
| 6 | `0006_economy` | Güter, Einwohner, Rohstoffe, Ausrüstung, Flottenstärke. Das Szenario wird neu importiert. |
| 7 | `0007_seas` | Seegebiete, Häfen und Meerengen, Aufstellung auch auf See. `navy` entfällt. Das Szenario wird neu importiert. |
| 8 | `0008_epoch` | Stunde 0 ist der 01.02.1933. Alle Stunden werden um 25.536 verschoben, die Daten bleiben gleich. |
| 9 | `0009_research` | Technologien mit Voraussetzungen, Wirkungen und Ursprungsländern, starke Zweige, Schutz und Nachfolger der Truppentypen. Das Szenario wird neu importiert. |
| 10 | `0010_world_order` | Beginn der eigenen Ziele und Zahl der Großmächte. Das Szenario wird neu importiert. |
| 11 | `0011_air_forces` | Reichweite der Flugzeuge. Das Szenario wird neu importiert. |
| 12 | `0012_population_growth` | Wachstumsregionen. Das Szenario wird neu importiert. |
| 13 | `0013_land` | Gelände, Wetter, Flüsse und Festungen. Das Szenario wird neu importiert. |
| 14 | `0014_events` | Ereignisse, `country.name_form`. Das Szenario wird neu importiert. |
| 15 | `0015_finance` | Regeln für Schulden und Krisen, Startlage. Das Szenario wird neu importiert. |
| 16 | `0016_politics` | Bewegungen, Regeln und Startlage der Innenpolitik. Das Szenario wird neu importiert. |
| 17 | `0017_colonies` | Kolonien mit ihren Heimatprovinzen, abhängige Staaten zu Beginn. Das Szenario wird neu importiert. |
| 18 | `0018_split_provinces` | Frühere Provinz geteilter Provinzen. Das Szenario wird neu importiert. |

## Spielstände

Eigene Dateien `save-<Name>.wdsave` unter `user://saves`, siehe [ADR 0012](adr/0012-save-games.md).
Migrationen liegen in `Persistence/SaveMigrations/`, `PRAGMA application_id` ist `0x57445356` („WDSV“).

| Tabelle | Spalten | Zweck |
| --- | --- | --- |
| `game` | `scenario_id`, `hour`, `player_id`, `next_division_id`, `next_army_group_id`, `lacks_fleets`, `lacks_air_forces` | Genau eine Zeile |
| `province_owner` | `province_id`, `country_id`, `controller_id` | Besitzer und Land, das die Provinz hält |
| `division` | `id`, `name`, `short_name`, `unit_type_id`, `country_id`, `place_id`, `stage_hours_left`, `strength`, `organisation`, `is_retreating`, `army_group_id`, `mission`, `origin_id` | Alle Divisionen |
| `division_path` | `division_id`, `step`, `place_id` | Noch zu erreichende Provinzen und Seegebiete |
| `war` | `first_country_id`, `second_country_id`, `since_hour` | Laufende Kriege mit Beginn |
| `treaty` | `first_country_id`, `second_country_id`, `kind`, `until_hour` | Geltende Verträge |
| `offer` | `from_country_id`, `to_country_id`, `kind`, `expires_hour`, `until_hour` | Offene Angebote |
| `army_group` | `id`, `country_id`, `number`, `order_name`, `target_country_id` | Armeegruppen mit Auftrag |
| `economy` | `country_id`, `formed_divisions`, `mode`, `mode_since_hour`, `construction_percent`, `money`, `fallen`, `lacks_fuel`, `modernisation_percent`, `modernisation_work`, `social`, `science`, `social_level`, `science_level`, `mourned`, `debt`, `borrows_when_short`, `no_credit_until_hour`, `crisis`, `crisis_peak`, `crisis_policy`, `last_crisis_hour` | Ausrichtung, Kasse, Ausgaben, Gefallene, Schulden und Krise je Land |
| `economy_good` | `country_id`, `good_id`, `stock`, `usage`, `may_import`, `may_export` | Lager, geglätteter Verbrauch und Handel |
| `division_queue` | `country_id`, `position`, `unit_type_id`, `progress` | Divisionen in Aufstellung |
| `construction_queue` | `country_id`, `position`, `province_id`, `progress`, `is_fortification` | Fabriken und Festungen im Bau |
| `province_population` | `province_id`, `count` | Einwohner in Tausendsteln einer Person |
| `province_fortification` | `province_id`, `level` | Festungen, deren Stufe sich geändert hat |
| `province_factories` | `province_id`, `count` | Fabriken in Provinzen, deren Zahl sich geändert hat |
| `research` | `country_id`, `is_automatic` | Länder mit Forschung |
| `research_known` | `country_id`, `technology_id` | Bekannte Technologien |
| `research_progress` | `country_id`, `technology_id`, `points` | Begonnene Technologien |
| `memory` | `holder_id`, `about_id`, `kind`, `since_hour` | Woran sich Länder erinnern |
| `province_damage` | `province_id`, `permille` | Durch Bomben ausgefallener Teil der Fabriken in Tausendsteln |
| `unrest` | `country_id`, `points` | Unruhe in besetzten Ländern, 0 bis 1000 |
| `research_queue` | `country_id`, `position`, `technology_id` | Liste der Forscher |
| `peace_conference` | `loser_id`, `victor_id`, `ends_hour` | Eroberte Länder, über die der Sieger noch entscheidet |
| `peace_conference_partner` | `loser_id`, `victor_id`, `country_id` | Wer ebenfalls gegen den Verlierer kämpfte |
| `peace_conference_province` | `loser_id`, `victor_id`, `province_id` | Provinzen der Konferenz |
| `peace_duty` | `country_id`, `to_id`, `percent`, `is_disarmed`, `until_hour` | Zahlungen und Abrüstung nach einem Frieden |
| `event_state` | `id`, `random` | Zustand des Zufallsgenerators |
| `open_event` | `event_id`, `country_id`, `partner_id`, `province_id`, `ends_hour` | Ereignisse, über die noch zu entscheiden ist |
| `planned_event` | `position`, `event_id`, `country_id`, `partner_id`, `due_hour` | Folgeereignisse |
| `past_event` | `event_id`, `country_id`, `hour` | Letztes Auftreten je Land |
| `temporary_improvement` | `position`, `country_id`, `kind`, `percent`, `until_hour`, `event_id` | Verbesserungen auf Zeit |
| `news` | `position`, `hour`, `kind`, `importance`, `first_id`, `second_id`, `subject`, `number`, `province_id` | Nachrichten für die Zeitung |
| `politics` | `country_id`, `form`, `ruling_id`, `satisfaction`, `weariness`, `new_fallen`, `policy`, `next_election_hour`, `form_since_hour`, `ruling_since_hour` | Innenpolitik der Länder |
| `politics_support` | `country_id`, `party_id`, `permille` | Anhänger der Bewegungen in Tausendsteln |
| `dependency` | `subject_id`, `overlord_id`, `since_hour`, `autonomy` | Abhängige Staaten |
| `founded_country` | `country_id`, `since_hour` | Länder, die im Spiel entstanden sind |
| `foreign_support` | `supporter_id`, `recipient_id`, `since_hour`, `money_percent`, `arms_percent`, `tension`, `money`, `arms` | Hilfe für Kriegsparteien und Bewegungen, Spannung von 0 bis 1000 |
| `nuclear_force` | `country_id`, `percent`, `has_plants`, `work`, `warheads`, `retaliates`, `is_known`, `shock` | Atomprogramme und Sprengköpfe |
| `province_fallout` | `province_id`, `permille` | Verstrahlung in Tausendsteln |
| `ally_wish` | `from_id`, `to_id`, `kind`, `state`, `until_hour`, `province_id`, `percent`, `start_hour`, `has_from_come`, `has_to_come` | Bitten und Abmachungen unter Verbündeten |

| Version | Migration | Änderung |
| --- | --- | --- |
| 1 | `0001_initial` | Alle Tabellen |
| 2 | `0002_war` | Kriege, Besatzung, Zustand der Divisionen, Armeegruppen, Produktion. Ältere Spiele laufen im Frieden mit vollständigen Divisionen weiter. |
| 3 | `0003_diplomacy` | Verträge, Angebote, Beginn der Kriege. Ältere Spiele laufen ohne Verträge weiter, ihre Kriege zählen ab dem Speichern. |
| 4 | `0004_economy` | Wirtschaft ersetzt `production` und `production_queue`. Ältere Spiele laufen mit Aufrüstung, leeren Lagern und etwas Geld weiter. |
| 5 | `0005_fleets` | Orte können auf See liegen. Ältere Spiele bekommen beim Laden die Flotten des Szenarios. |
| 6 | `0006_epoch` | Stunde 0 ist der 01.02.1933. Alle Stunden werden verschoben, die Daten bleiben gleich. |
| 7 | `0007_research` | Forschung und Modernisierung. Ältere Spiele bekommen beim Laden das zu ihrem Datum übliche Wissen. |
| 8 | `0008_relations` | Erinnerungen der Länder und Unruhe. In älteren Spielen beginnen beide leer. |
| 9 | `0009_air_forces` | Aufgaben der Geschwader und Schäden an Fabriken. Ältere Spiele bekommen beim Laden Flugzeuge und das übliche Wissen darüber. |
| 10 | `0010_population` | Einwohner je Provinz, Ausgaben für Soziales und Wissenschaft. Ältere Spiele bekommen beim Laden die bis dahin üblichen Einwohner. |
| 11 | `0011_fortifications` | Festungen und ihr Bau. Ältere Spiele beginnen mit den Festungen des Szenarios. |
| 12 | `0012_peace` | Friedenskonferenzen und Pflichten. In älteren Spielen gibt es noch keine. |
| 13 | `0013_events` | Ereignisse und Nachrichten. In älteren Spielen beginnt die Zeitung leer, vergangene Ereignisse werden nicht nachgeholt. |
| 14 | `0014_finances` | Schulden und Krisen. Ältere Spiele laufen ohne beides weiter. |
| 15 | `0015_politics` | Innenpolitik. Ältere Spiele beginnen mit der Lage, die die geschichtlichen Machtwechsel bis zu ihrem Datum gebracht hätten. |
| 16 | `0016_dependencies` | Gegründete Länder und abhängige Staaten. Ältere Spiele bekommen die abhängigen Staaten des Szenarios, soweit beide Länder in Frieden leben. |
| 17 | `0017_foreign_support` | Hilfe in fremden Kriegen und Herkunftsland der Freiwilligen. Ältere Spiele beginnen ohne Hilfen. |
| 18 | `0018_nuclear_weapons` | Atomwaffen, Verstrahlung und `soot` (Ruß am Himmel) in `game`. Ältere Spiele beginnen ohne all das. |
| 19 | `0019_ally_wishes` | Absprachen unter Verbündeten. Ältere Spiele beginnen ohne welche. |
