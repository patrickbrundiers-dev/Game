-- What countries remember about each other, and how restive conquered ones are. In older games nobody remembers anything yet.
CREATE TABLE memory (
    holder_id  TEXT    NOT NULL,
    about_id   TEXT    NOT NULL,
    kind       TEXT    NOT NULL,
    since_hour INTEGER NOT NULL,
    PRIMARY KEY (holder_id, about_id, kind)
) STRICT;

CREATE TABLE unrest (
    country_id TEXT    NOT NULL PRIMARY KEY,
    points     INTEGER NOT NULL
) STRICT;
