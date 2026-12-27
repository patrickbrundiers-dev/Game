-- The treaties of the scenario and the aims of the computer. The scenario is imported again, because older files do not contain them.
CREATE TABLE treaty_plan (
    position       INTEGER NOT NULL PRIMARY KEY,
    kind           TEXT    NOT NULL,
    first_id       TEXT    NOT NULL REFERENCES country (id),
    second_id      TEXT    NOT NULL REFERENCES country (id),
    from_hour      INTEGER NOT NULL,
    until_hour     INTEGER
) STRICT;

CREATE TABLE war_goal (
    position   INTEGER NOT NULL PRIMARY KEY,
    country_id TEXT    NOT NULL REFERENCES country (id),
    target_id  TEXT    NOT NULL REFERENCES country (id),
    from_hour  INTEGER NOT NULL
) STRICT;

DELETE FROM metadata WHERE key = 'scenario.checksum';
