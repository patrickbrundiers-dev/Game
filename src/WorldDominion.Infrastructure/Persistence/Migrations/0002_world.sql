-- Static data of the current scenario. Gameplay data and geometry are kept apart.
CREATE TABLE country (
    id                TEXT    NOT NULL PRIMARY KEY,
    name              TEXT    NOT NULL,
    official_name     TEXT    NOT NULL,
    government        TEXT    NOT NULL,
    capital_name      TEXT    NOT NULL,
    capital_longitude REAL    NOT NULL,
    capital_latitude  REAL    NOT NULL,
    color_rgb         INTEGER NOT NULL,
    playable          INTEGER NOT NULL CHECK (playable IN (0, 1))
) STRICT;

CREATE TABLE province (
    id       TEXT    NOT NULL PRIMARY KEY,
    name     TEXT    NOT NULL,
    area_km2 INTEGER NOT NULL
) STRICT;

-- An owner is valid from the given game hour until a later row replaces it.
CREATE TABLE province_ownership (
    province_id     TEXT    NOT NULL REFERENCES province (id),
    valid_from_hour INTEGER NOT NULL,
    country_id      TEXT    NOT NULL REFERENCES country (id),
    PRIMARY KEY (province_id, valid_from_hour)
) STRICT;

CREATE TABLE province_geometry (
    province_id TEXT NOT NULL PRIMARY KEY REFERENCES province (id),
    polygons    BLOB NOT NULL
) STRICT;

CREATE TABLE lake (
    id       INTEGER NOT NULL PRIMARY KEY,
    polygons BLOB    NOT NULL
) STRICT;
