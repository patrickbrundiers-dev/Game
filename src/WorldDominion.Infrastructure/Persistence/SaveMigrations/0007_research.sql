-- Research of every country. Older games have no rows here, so every country gets what is usual at that time.
CREATE TABLE research (
    country_id   TEXT    NOT NULL PRIMARY KEY,
    is_automatic INTEGER NOT NULL
) STRICT;

CREATE TABLE research_known (
    country_id    TEXT NOT NULL REFERENCES research (country_id),
    technology_id TEXT NOT NULL,
    PRIMARY KEY (country_id, technology_id)
) STRICT;

CREATE TABLE research_progress (
    country_id    TEXT    NOT NULL REFERENCES research (country_id),
    technology_id TEXT    NOT NULL,
    points        INTEGER NOT NULL,
    PRIMARY KEY (country_id, technology_id)
) STRICT;

CREATE TABLE research_queue (
    country_id    TEXT    NOT NULL REFERENCES research (country_id),
    position      INTEGER NOT NULL,
    technology_id TEXT    NOT NULL,
    PRIMARY KEY (country_id, position)
) STRICT;

ALTER TABLE economy ADD COLUMN modernisation_percent INTEGER NOT NULL DEFAULT 15;
ALTER TABLE economy ADD COLUMN modernisation_work INTEGER NOT NULL DEFAULT 0;
