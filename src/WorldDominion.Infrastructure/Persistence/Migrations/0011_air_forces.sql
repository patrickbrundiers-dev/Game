-- How far aircraft can attack from their airfield. The scenario is imported again, because older files do not contain any aircraft.
ALTER TABLE unit_type ADD COLUMN range_km INTEGER NOT NULL DEFAULT 0;

DELETE FROM metadata WHERE key = 'scenario.checksum';
