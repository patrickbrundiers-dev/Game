-- The technology tree, and unit types that need a technology. The scenario is imported again, because older files do not
-- contain it.
CREATE TABLE technology (
    position INTEGER NOT NULL PRIMARY KEY,
    id       TEXT    NOT NULL UNIQUE,
    name     TEXT    NOT NULL,
    text     TEXT    NOT NULL,
    branch   TEXT    NOT NULL,
    year     INTEGER NOT NULL,
    cost     INTEGER NOT NULL,
    -- National technologies are closed to all countries that did not develop them.
    is_national INTEGER NOT NULL
) STRICT;

-- The countries that developed a technology.
CREATE TABLE technology_origin (
    technology_id TEXT    NOT NULL REFERENCES technology (id),
    position      INTEGER NOT NULL,
    country_id    TEXT    NOT NULL REFERENCES country (id),
    year          INTEGER NOT NULL,
    PRIMARY KEY (technology_id, position)
) STRICT;

CREATE TABLE technology_requirement (
    technology_id TEXT    NOT NULL REFERENCES technology (id),
    position      INTEGER NOT NULL,
    required_id   TEXT    NOT NULL REFERENCES technology (id),
    PRIMARY KEY (technology_id, position)
) STRICT;

-- Without a class of units, the effect is for all of them or has nothing to do with units.
CREATE TABLE technology_effect (
    technology_id TEXT    NOT NULL REFERENCES technology (id),
    position      INTEGER NOT NULL,
    kind          TEXT    NOT NULL,
    units         TEXT,
    percent       INTEGER NOT NULL,
    PRIMARY KEY (technology_id, position)
) STRICT;

CREATE TABLE country_strength (
    country_id TEXT    NOT NULL REFERENCES country (id),
    position   INTEGER NOT NULL,
    branch     TEXT    NOT NULL,
    PRIMARY KEY (country_id, position)
) STRICT;

ALTER TABLE country ADD COLUMN known_until INTEGER NOT NULL DEFAULT 0;
ALTER TABLE unit_type ADD COLUMN protection INTEGER NOT NULL DEFAULT 100;
ALTER TABLE unit_type ADD COLUMN technology_id TEXT;
ALTER TABLE unit_type ADD COLUMN successor_id TEXT;

DELETE FROM metadata WHERE key = 'scenario.checksum';
