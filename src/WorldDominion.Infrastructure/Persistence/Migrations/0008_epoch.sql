-- Hour 0 is now 1933-02-01 instead of 1936-01-01, which is 1,064 days or 25,536 hours earlier. All dates stay the same.
UPDATE metadata SET value = CAST(CAST(value AS INTEGER) + 25536 AS TEXT) WHERE key = 'scenario.start_hour';
UPDATE country SET ai_expansion_from_hour = ai_expansion_from_hour + 25536;
UPDATE treaty_plan SET from_hour = from_hour + 25536, until_hour = until_hour + 25536;
UPDATE war_goal SET from_hour = from_hour + 25536;
-- The hour is part of the key, so the rows move by way of negative numbers and never meet each other.
UPDATE province_ownership SET valid_from_hour = -1 - valid_from_hour;
UPDATE province_ownership SET valid_from_hour = 25535 - valid_from_hour;
