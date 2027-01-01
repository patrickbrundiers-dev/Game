-- The province of earlier versions of the scenario that a province was a part of.
ALTER TABLE province ADD COLUMN formerly TEXT;

DELETE FROM metadata WHERE key = 'scenario.checksum';
