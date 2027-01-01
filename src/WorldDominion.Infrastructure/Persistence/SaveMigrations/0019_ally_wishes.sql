-- What allies have asked each other for: arms, common landings, buildings and troops.
CREATE TABLE ally_wish (
    from_id       TEXT    NOT NULL,
    to_id         TEXT    NOT NULL,
    kind          TEXT    NOT NULL,
    state         TEXT    NOT NULL,
    until_hour    INTEGER NOT NULL,
    province_id   TEXT,
    percent       INTEGER NOT NULL,
    start_hour    INTEGER,
    has_from_come INTEGER NOT NULL,
    has_to_come   INTEGER NOT NULL,
    PRIMARY KEY (from_id, to_id, kind)
) STRICT;
