-- Events that wait for a decision, what became of the others, and the news. Older games begin with an empty book.
CREATE TABLE event_state (
    id     INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    random INTEGER NOT NULL
) STRICT;

CREATE TABLE open_event (
    event_id    TEXT    NOT NULL,
    country_id  TEXT    NOT NULL,
    partner_id  TEXT,
    province_id TEXT,
    ends_hour   INTEGER NOT NULL,
    PRIMARY KEY (event_id, country_id)
) STRICT;

CREATE TABLE planned_event (
    position   INTEGER NOT NULL PRIMARY KEY,
    event_id   TEXT    NOT NULL,
    country_id TEXT    NOT NULL,
    partner_id TEXT    NOT NULL,
    due_hour   INTEGER NOT NULL
) STRICT;

CREATE TABLE past_event (
    event_id   TEXT    NOT NULL,
    country_id TEXT    NOT NULL,
    hour       INTEGER NOT NULL,
    PRIMARY KEY (event_id, country_id)
) STRICT;

CREATE TABLE temporary_improvement (
    position   INTEGER NOT NULL PRIMARY KEY,
    country_id TEXT    NOT NULL,
    kind       TEXT    NOT NULL,
    percent    INTEGER NOT NULL,
    until_hour INTEGER NOT NULL,
    event_id   TEXT    NOT NULL
) STRICT;

CREATE TABLE news (
    position    INTEGER NOT NULL PRIMARY KEY,
    hour        INTEGER NOT NULL,
    kind        TEXT    NOT NULL,
    importance  INTEGER NOT NULL,
    first_id    TEXT    NOT NULL,
    second_id   TEXT,
    subject     TEXT,
    number      INTEGER NOT NULL,
    province_id TEXT
) STRICT;
