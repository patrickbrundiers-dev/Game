-- What can happen in the countries, and how their names behave in a sentence. The scenario is imported again, because older files do not tell.
ALTER TABLE country ADD COLUMN name_form TEXT NOT NULL DEFAULT 'Plain';

CREATE TABLE event_rules (
    id            INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    daily_chance  INTEGER NOT NULL,
    decision_days INTEGER NOT NULL
) STRICT;

CREATE TABLE world_event (
    id                 TEXT    NOT NULL PRIMARY KEY,
    title              TEXT    NOT NULL,
    text               TEXT    NOT NULL,
    trigger_kind       TEXT    NOT NULL,
    country_id         TEXT    REFERENCES country (id),
    partner            TEXT    NOT NULL,
    partner_country_id TEXT    REFERENCES country (id),
    place              TEXT    NOT NULL,
    from_hour          INTEGER,
    until_hour         INTEGER,
    weight             INTEGER NOT NULL,
    pause_years        INTEGER NOT NULL,
    importance         INTEGER NOT NULL
) STRICT;

CREATE TABLE event_condition (
    event_id      TEXT    NOT NULL REFERENCES world_event (id),
    position      INTEGER NOT NULL,
    kind          TEXT    NOT NULL,
    value         INTEGER NOT NULL,
    technology_id TEXT    REFERENCES technology (id),
    PRIMARY KEY (event_id, position)
) STRICT;

CREATE TABLE event_choice (
    event_id TEXT    NOT NULL REFERENCES world_event (id),
    position INTEGER NOT NULL,
    label    TEXT    NOT NULL,
    news     TEXT    NOT NULL,
    weight   INTEGER NOT NULL,
    PRIMARY KEY (event_id, position)
) STRICT;

CREATE TABLE event_effect (
    event_id   TEXT    NOT NULL,
    choice     INTEGER NOT NULL,
    position   INTEGER NOT NULL,
    kind       TEXT    NOT NULL,
    amount     INTEGER NOT NULL,
    days       INTEGER NOT NULL,
    improves   TEXT,
    next_id    TEXT    REFERENCES world_event (id) DEFERRABLE INITIALLY DEFERRED,
    country_id TEXT    REFERENCES country (id),
    PRIMARY KEY (event_id, choice, position),
    FOREIGN KEY (event_id, choice) REFERENCES event_choice (event_id, position)
) STRICT;

DELETE FROM metadata WHERE key = 'scenario.checksum';
