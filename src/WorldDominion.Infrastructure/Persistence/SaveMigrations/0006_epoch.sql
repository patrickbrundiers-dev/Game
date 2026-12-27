-- Hour 0 is now 1933-02-01 instead of 1936-01-01, which is 1,064 days or 25,536 hours earlier. All dates stay the same.
UPDATE game SET hour = hour + 25536;
UPDATE war SET since_hour = since_hour + 25536;
UPDATE treaty SET until_hour = until_hour + 25536;
UPDATE offer SET expires_hour = expires_hour + 25536, until_hour = until_hour + 25536;
UPDATE economy SET mode_since_hour = mode_since_hour + 25536;
