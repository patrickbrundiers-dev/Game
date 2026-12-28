-- Domestic politics. Older games have none here and begin with what history had brought by then.
CREATE TABLE politics (
    country_id         TEXT    NOT NULL PRIMARY KEY,
    form               TEXT    NOT NULL,
    ruling_id          TEXT    NOT NULL,
    satisfaction       INTEGER NOT NULL,
    weariness          INTEGER NOT NULL,
    new_fallen         INTEGER NOT NULL,
    policy             TEXT    NOT NULL,
    next_election_hour INTEGER,
    form_since_hour    INTEGER,
    ruling_since_hour  INTEGER
) STRICT;

CREATE TABLE politics_support (
    country_id TEXT    NOT NULL REFERENCES politics (country_id),
    party_id   TEXT    NOT NULL,
    permille   INTEGER NOT NULL,
    PRIMARY KEY (country_id, party_id)
) STRICT;
