-- Countries that can come into being in colonies, and countries that depend on others at the start.
CREATE TABLE colony (
    country_id TEXT    NOT NULL PRIMARY KEY REFERENCES country (id),
    from_hour  INTEGER NOT NULL,
    until_hour INTEGER NOT NULL
) STRICT;

CREATE TABLE colony_province (
    province_id TEXT NOT NULL PRIMARY KEY REFERENCES province (id),
    country_id  TEXT NOT NULL REFERENCES colony (country_id)
) STRICT;

CREATE TABLE dependency_start (
    subject_id  TEXT    NOT NULL PRIMARY KEY REFERENCES country (id),
    overlord_id TEXT    NOT NULL REFERENCES country (id),
    autonomy    INTEGER NOT NULL
) STRICT;

DELETE FROM metadata WHERE key = 'scenario.checksum';
