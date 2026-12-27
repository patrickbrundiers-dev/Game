-- Goods, population, raw materials and what everything costs. The scenario is imported again, because older files do not contain them.
ALTER TABLE country ADD COLUMN economy TEXT NOT NULL DEFAULT 'Peace';
ALTER TABLE country ADD COLUMN navy INTEGER NOT NULL DEFAULT 0;
ALTER TABLE province ADD COLUMN population INTEGER NOT NULL DEFAULT 0;
ALTER TABLE unit_type ADD COLUMN soldiers INTEGER NOT NULL DEFAULT 0;

CREATE TABLE good (
    position INTEGER NOT NULL PRIMARY KEY,
    id       TEXT    NOT NULL UNIQUE,
    name     TEXT    NOT NULL,
    price    INTEGER NOT NULL,
    work     INTEGER NOT NULL
) STRICT;

-- Every quantity of a good. The purpose is Input (owner: good), Deposit (province), Equipment or DailyNeed (unit type)
-- or Factory (no owner).
CREATE TABLE good_amount (
    purpose  TEXT    NOT NULL,
    owner_id TEXT    NOT NULL,
    good_id  TEXT    NOT NULL REFERENCES good (id),
    amount   INTEGER NOT NULL CHECK (amount > 0),
    PRIMARY KEY (purpose, owner_id, good_id)
) STRICT;

DELETE FROM metadata WHERE key = 'scenario.checksum';
