-- Sea zones, and fleets as divisions at sea instead of one number per country. The scenario is imported again, because
-- older files do not contain them.
CREATE TABLE sea_zone (
    position         INTEGER NOT NULL PRIMARY KEY,
    id               TEXT    NOT NULL UNIQUE,
    name             TEXT    NOT NULL,
    centre_longitude INTEGER NOT NULL,
    centre_latitude  INTEGER NOT NULL,
    polygons         BLOB    NOT NULL
) STRICT;

CREATE TABLE sea_link (
    from_id TEXT NOT NULL REFERENCES sea_zone (id),
    to_id   TEXT NOT NULL REFERENCES sea_zone (id),
    PRIMARY KEY (from_id, to_id)
) STRICT;

CREATE TABLE sea_coast (
    zone_id     TEXT NOT NULL REFERENCES sea_zone (id),
    province_id TEXT NOT NULL REFERENCES province (id),
    PRIMARY KEY (zone_id, province_id)
) STRICT;

CREATE TABLE strait_guard (
    first_id    TEXT NOT NULL REFERENCES sea_zone (id),
    second_id   TEXT NOT NULL REFERENCES sea_zone (id),
    province_id TEXT NOT NULL REFERENCES province (id),
    PRIMARY KEY (first_id, second_id, province_id)
) STRICT;

-- The place is a province or a sea zone.
DROP TABLE division_start;
CREATE TABLE division_start (
    id           INTEGER NOT NULL PRIMARY KEY,
    name         TEXT    NOT NULL,
    short_name   TEXT    NOT NULL,
    unit_type_id TEXT    NOT NULL REFERENCES unit_type (id),
    country_id   TEXT    NOT NULL REFERENCES country (id),
    place_id     TEXT    NOT NULL
) STRICT;

ALTER TABLE country DROP COLUMN navy;

DELETE FROM metadata WHERE key = 'scenario.checksum';
