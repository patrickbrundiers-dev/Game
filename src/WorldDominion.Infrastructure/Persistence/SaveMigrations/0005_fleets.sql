-- Divisions can be at sea. Older games get the fleets of the scenario when they are continued.
ALTER TABLE game ADD COLUMN lacks_fleets INTEGER NOT NULL DEFAULT 0;
UPDATE game SET lacks_fleets = 1;
ALTER TABLE division RENAME COLUMN province_id TO place_id;
ALTER TABLE division_path RENAME COLUMN province_id TO place_id;
