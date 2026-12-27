-- Wars, occupied provinces, the condition of divisions, army groups and production.
-- Older games continue in peace: owners hold their provinces and all divisions are complete.
ALTER TABLE game ADD COLUMN next_army_group_id INTEGER NOT NULL DEFAULT 1;

ALTER TABLE province_owner ADD COLUMN controller_id TEXT NOT NULL DEFAULT '';
UPDATE province_owner SET controller_id = country_id;

CREATE TABLE war (
    first_country_id  TEXT NOT NULL,
    second_country_id TEXT NOT NULL,
    PRIMARY KEY (first_country_id, second_country_id)
) STRICT;

-- The order is None, Hold or Attack.
CREATE TABLE army_group (
    id                INTEGER NOT NULL PRIMARY KEY,
    country_id        TEXT    NOT NULL,
    number            INTEGER NOT NULL,
    order_name        TEXT    NOT NULL,
    target_country_id TEXT
) STRICT;

-- Strength and organisation go from 0 to 10,000.
ALTER TABLE division ADD COLUMN strength INTEGER NOT NULL DEFAULT 10000;
ALTER TABLE division ADD COLUMN organisation INTEGER NOT NULL DEFAULT 10000;
ALTER TABLE division ADD COLUMN is_retreating INTEGER NOT NULL DEFAULT 0;
ALTER TABLE division ADD COLUMN army_group_id INTEGER REFERENCES army_group (id);

CREATE TABLE production (
    country_id       TEXT    NOT NULL PRIMARY KEY,
    formed_divisions INTEGER NOT NULL
) STRICT;

-- Progress is counted in thousandths of a factory day.
CREATE TABLE production_queue (
    country_id   TEXT    NOT NULL REFERENCES production (country_id),
    position     INTEGER NOT NULL,
    unit_type_id TEXT    NOT NULL,
    progress     INTEGER NOT NULL,
    PRIMARY KEY (country_id, position)
) STRICT;
