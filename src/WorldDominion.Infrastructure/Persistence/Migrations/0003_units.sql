-- Unit types and the divisions that exist when the scenario begins.
CREATE TABLE unit_type (
    id         TEXT    NOT NULL PRIMARY KEY,
    name       TEXT    NOT NULL,
    symbol     TEXT    NOT NULL,
    km_per_day INTEGER NOT NULL CHECK (km_per_day > 0)
) STRICT;

CREATE TABLE division_start (
    id           INTEGER NOT NULL PRIMARY KEY,
    name         TEXT    NOT NULL,
    short_name   TEXT    NOT NULL,
    unit_type_id TEXT    NOT NULL REFERENCES unit_type (id),
    country_id   TEXT    NOT NULL REFERENCES country (id),
    province_id  TEXT    NOT NULL REFERENCES province (id)
) STRICT;

-- Forces a new import, because the stored scenario has no units yet.
DELETE FROM metadata WHERE key = 'scenario.checksum';
