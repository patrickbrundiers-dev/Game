-- What terrain, weather, rivers and fortifications do to troops. The scenario is imported again, because older files do not tell.
CREATE TABLE land (
    id                    INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    river_penalty         INTEGER NOT NULL,
    fortification_levels  INTEGER NOT NULL,
    fortification_penalty INTEGER NOT NULL,
    fortification_cost    INTEGER NOT NULL
) STRICT;

CREATE TABLE terrain (
    id              TEXT    NOT NULL PRIMARY KEY,
    name            TEXT    NOT NULL,
    attack_penalty  INTEGER NOT NULL,
    vehicle_penalty INTEGER NOT NULL,
    march_percent   INTEGER NOT NULL
) STRICT;

CREATE TABLE weather (
    ground           TEXT    NOT NULL PRIMARY KEY,
    name             TEXT    NOT NULL,
    attack_penalty   INTEGER NOT NULL,
    march_percent    INTEGER NOT NULL,
    recovery_percent INTEGER NOT NULL
) STRICT;

CREATE TABLE river (
    first_id  TEXT NOT NULL REFERENCES province (id),
    second_id TEXT NOT NULL REFERENCES province (id),
    PRIMARY KEY (first_id, second_id)
) STRICT;

ALTER TABLE province ADD COLUMN terrain_id TEXT REFERENCES terrain (id);
ALTER TABLE province ADD COLUMN climate TEXT NOT NULL DEFAULT '';
ALTER TABLE province ADD COLUMN fortification INTEGER NOT NULL DEFAULT 0;

DELETE FROM metadata WHERE key = 'scenario.checksum';
