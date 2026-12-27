-- How the population of every province grows. The scenario is imported again, because older files do not tell.
CREATE TABLE population_region (
    id   TEXT NOT NULL PRIMARY KEY,
    name TEXT NOT NULL
) STRICT;

CREATE TABLE population_growth (
    region_id TEXT    NOT NULL REFERENCES population_region (id),
    year      INTEGER NOT NULL,
    rate      INTEGER NOT NULL,
    PRIMARY KEY (region_id, year)
) STRICT;

ALTER TABLE province ADD COLUMN region_id TEXT REFERENCES population_region (id);

DELETE FROM metadata WHERE key = 'scenario.checksum';
