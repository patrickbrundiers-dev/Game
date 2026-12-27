-- Treaties and proposals. Older games continue without treaties, and their wars count from the hour of saving.
ALTER TABLE war ADD COLUMN since_hour INTEGER NOT NULL DEFAULT 0;
UPDATE war SET since_hour = (SELECT hour FROM game);

-- The kind is Alliance, Guarantee or NonAggression.
CREATE TABLE treaty (
    first_country_id  TEXT NOT NULL,
    second_country_id TEXT NOT NULL,
    kind              TEXT NOT NULL,
    until_hour        INTEGER,
    PRIMARY KEY (first_country_id, second_country_id, kind)
) STRICT;

-- The kind is Alliance, NonAggression, StatusQuoPeace or ConquestPeace.
CREATE TABLE offer (
    from_country_id TEXT    NOT NULL,
    to_country_id   TEXT    NOT NULL,
    kind            TEXT    NOT NULL,
    expires_hour    INTEGER NOT NULL,
    until_hour      INTEGER,
    PRIMARY KEY (from_country_id, to_country_id, kind)
) STRICT;
