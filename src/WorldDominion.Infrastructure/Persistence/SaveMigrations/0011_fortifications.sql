-- Fortifications that differ from the scenario. Older games have none of them, so that they get those of the scenario.
CREATE TABLE province_fortification (
    province_id TEXT    NOT NULL PRIMARY KEY,
    level       INTEGER NOT NULL
) STRICT;

ALTER TABLE construction_queue ADD COLUMN is_fortification INTEGER NOT NULL DEFAULT 0;
