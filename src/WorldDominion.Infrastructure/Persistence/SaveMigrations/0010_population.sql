-- Inhabitants in thousandths of a person. Older games have none, so that they get as many as are usual by then.
CREATE TABLE province_population (
    province_id TEXT    NOT NULL PRIMARY KEY,
    count       INTEGER NOT NULL
) STRICT;

-- What a country spends on its people and on science, what has come of it, and the fallen who are still counted as inhabitants.
ALTER TABLE economy ADD COLUMN social INTEGER NOT NULL DEFAULT 0;
ALTER TABLE economy ADD COLUMN science INTEGER NOT NULL DEFAULT 0;
ALTER TABLE economy ADD COLUMN social_level INTEGER NOT NULL DEFAULT 0;
ALTER TABLE economy ADD COLUMN science_level INTEGER NOT NULL DEFAULT 0;
ALTER TABLE economy ADD COLUMN mourned INTEGER NOT NULL DEFAULT 0;
