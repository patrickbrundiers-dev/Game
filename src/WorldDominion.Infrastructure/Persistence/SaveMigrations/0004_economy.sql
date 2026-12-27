-- Goods, money and factories under construction. Countries without a row begin as at the start of the scenario.
CREATE TABLE economy (
    country_id           TEXT    NOT NULL PRIMARY KEY,
    formed_divisions     INTEGER NOT NULL,
    mode                 TEXT    NOT NULL,
    mode_since_hour      INTEGER,
    construction_percent INTEGER NOT NULL,
    money                INTEGER NOT NULL,
    fallen               INTEGER NOT NULL,
    lacks_fuel           INTEGER NOT NULL
) STRICT;

CREATE TABLE economy_good (
    country_id TEXT    NOT NULL REFERENCES economy (country_id),
    good_id    TEXT    NOT NULL,
    stock      INTEGER NOT NULL,
    usage      INTEGER NOT NULL,
    may_import INTEGER NOT NULL,
    may_export INTEGER NOT NULL,
    PRIMARY KEY (country_id, good_id)
) STRICT;

CREATE TABLE division_queue (
    country_id   TEXT    NOT NULL REFERENCES economy (country_id),
    position     INTEGER NOT NULL,
    unit_type_id TEXT    NOT NULL,
    progress     INTEGER NOT NULL,
    PRIMARY KEY (country_id, position)
) STRICT;

CREATE TABLE construction_queue (
    country_id  TEXT    NOT NULL REFERENCES economy (country_id),
    position    INTEGER NOT NULL,
    province_id TEXT    NOT NULL,
    progress    INTEGER NOT NULL,
    PRIMARY KEY (country_id, position)
) STRICT;

-- Only provinces whose number of factories has changed since the start.
CREATE TABLE province_factories (
    province_id TEXT    NOT NULL PRIMARY KEY,
    count       INTEGER NOT NULL
) STRICT;

-- Older games go on with empty stores and a little money. Progress no longer contains the work in the equipment, which is
-- at least three quarters of the former price.
INSERT INTO economy SELECT country_id, formed_divisions, 'Rearmament', NULL, 50, 1000000, 0, 0 FROM production;
INSERT INTO division_queue SELECT country_id, position, unit_type_id, progress / 4 FROM production_queue;
DROP TABLE production_queue;
DROP TABLE production;
