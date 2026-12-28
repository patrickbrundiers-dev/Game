-- Rules for domestic politics. The scenario is imported again, because older files do not tell.
CREATE TABLE politics_rules (
    id              INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    election_months INTEGER NOT NULL,
    most_loss       INTEGER NOT NULL,
    unrest_limit    INTEGER NOT NULL,
    democracy_limit INTEGER NOT NULL
) STRICT;

CREATE TABLE party (
    id            TEXT    NOT NULL PRIMARY KEY,
    name          TEXT    NOT NULL,
    color_rgb     INTEGER NOT NULL,
    form          TEXT    NOT NULL,
    is_radical    INTEGER NOT NULL CHECK (is_radical IN (0, 1)),
    aggression    INTEGER NOT NULL,
    usual_support INTEGER NOT NULL
) STRICT;

CREATE TABLE party_effect (
    party_id TEXT    NOT NULL REFERENCES party (id),
    position INTEGER NOT NULL,
    kind     TEXT    NOT NULL,
    percent  INTEGER NOT NULL,
    PRIMARY KEY (party_id, position)
) STRICT;

CREATE TABLE party_trend (
    party_id TEXT    NOT NULL REFERENCES party (id),
    year     INTEGER NOT NULL,
    percent  INTEGER NOT NULL,
    PRIMARY KEY (party_id, year)
) STRICT;

CREATE TABLE politics_start (
    country_id         TEXT    NOT NULL PRIMARY KEY REFERENCES country (id),
    form               TEXT    NOT NULL,
    ruling_id          TEXT    NOT NULL REFERENCES party (id),
    satisfaction       INTEGER NOT NULL,
    election_months    INTEGER NOT NULL,
    next_election_hour INTEGER
) STRICT;

CREATE TABLE politics_start_party (
    country_id TEXT    NOT NULL REFERENCES politics_start (country_id),
    party_id   TEXT    NOT NULL REFERENCES party (id),
    support    INTEGER,
    name       TEXT,
    PRIMARY KEY (country_id, party_id)
) STRICT;

ALTER TABLE event_effect ADD COLUMN party_id TEXT;
ALTER TABLE event_effect ADD COLUMN form TEXT;

DELETE FROM metadata WHERE key = 'scenario.checksum';
