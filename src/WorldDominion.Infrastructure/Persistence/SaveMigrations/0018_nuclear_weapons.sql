-- Nuclear weapons, contaminated provinces and the soot in the sky.
ALTER TABLE game ADD COLUMN soot INTEGER NOT NULL DEFAULT 0;

CREATE TABLE nuclear_force (
    country_id  TEXT    NOT NULL PRIMARY KEY,
    percent     INTEGER NOT NULL,
    has_plants  INTEGER NOT NULL,
    work        INTEGER NOT NULL,
    warheads    INTEGER NOT NULL,
    retaliates  INTEGER NOT NULL,
    is_known    INTEGER NOT NULL,
    shock       INTEGER NOT NULL
) STRICT;

CREATE TABLE province_fallout (
    province_id TEXT    NOT NULL PRIMARY KEY,
    permille    INTEGER NOT NULL
) STRICT;
