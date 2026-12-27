-- One saved game per file. IDs refer to the scenario, which is not part of the file.
CREATE TABLE game (
    id               INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    scenario_id      TEXT    NOT NULL,
    hour             INTEGER NOT NULL,
    player_id        TEXT    NOT NULL,
    next_division_id INTEGER NOT NULL
) STRICT;

CREATE TABLE province_owner (
    province_id TEXT NOT NULL PRIMARY KEY,
    country_id  TEXT NOT NULL
) STRICT;

CREATE TABLE division (
    id               INTEGER NOT NULL PRIMARY KEY,
    name             TEXT    NOT NULL,
    short_name       TEXT    NOT NULL,
    unit_type_id     TEXT    NOT NULL,
    country_id       TEXT    NOT NULL,
    province_id      TEXT    NOT NULL,
    stage_hours_left INTEGER NOT NULL
) STRICT;

CREATE TABLE division_path (
    division_id INTEGER NOT NULL REFERENCES division (id),
    step        INTEGER NOT NULL,
    province_id TEXT    NOT NULL,
    PRIMARY KEY (division_id, step)
) STRICT;
