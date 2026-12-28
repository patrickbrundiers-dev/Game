-- Dependent countries, and colonies that have become countries. Older games get the dependencies of the scenario when they are continued.
ALTER TABLE game ADD COLUMN lacks_dependencies INTEGER NOT NULL DEFAULT 0;
UPDATE game SET lacks_dependencies = 1;

CREATE TABLE dependency (
    subject_id  TEXT    NOT NULL PRIMARY KEY,
    overlord_id TEXT    NOT NULL,
    since_hour  INTEGER NOT NULL,
    autonomy    INTEGER NOT NULL
) STRICT;

CREATE TABLE founded_country (
    country_id TEXT    NOT NULL PRIMARY KEY,
    since_hour INTEGER NOT NULL
) STRICT;
