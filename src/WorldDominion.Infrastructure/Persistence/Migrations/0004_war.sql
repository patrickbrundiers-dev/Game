-- What war, production and the computer's decisions need. The defaults only fill rows that are replaced by the next import.
ALTER TABLE country ADD COLUMN capital_province_id TEXT NOT NULL DEFAULT '';
ALTER TABLE country ADD COLUMN ai_aggression INTEGER NOT NULL DEFAULT 0;
ALTER TABLE country ADD COLUMN ai_expansion_from_hour INTEGER NOT NULL DEFAULT 0;
ALTER TABLE province ADD COLUMN industry INTEGER NOT NULL DEFAULT 0;
ALTER TABLE unit_type ADD COLUMN attack INTEGER NOT NULL DEFAULT 0;
ALTER TABLE unit_type ADD COLUMN defense INTEGER NOT NULL DEFAULT 0;
ALTER TABLE unit_type ADD COLUMN cost INTEGER NOT NULL DEFAULT 0;
ALTER TABLE unit_type ADD COLUMN division_name TEXT NOT NULL DEFAULT '';
ALTER TABLE unit_type ADD COLUMN division_short_name TEXT NOT NULL DEFAULT '';

DELETE FROM metadata WHERE key = 'scenario.checksum';
