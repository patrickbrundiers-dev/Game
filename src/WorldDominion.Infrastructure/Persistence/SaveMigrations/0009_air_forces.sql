-- Wings of aircraft have a mission, and factories can be damaged. Older games get the aircraft of the scenario and what is
-- usual by then in the technology tree when they are continued.
ALTER TABLE game ADD COLUMN lacks_air_forces INTEGER NOT NULL DEFAULT 0;
UPDATE game SET lacks_air_forces = 1;
ALTER TABLE division ADD COLUMN mission TEXT NOT NULL DEFAULT 'Rest';

CREATE TABLE province_damage (
    province_id TEXT    NOT NULL PRIMARY KEY,
    permille    INTEGER NOT NULL
) STRICT;
