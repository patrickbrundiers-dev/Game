-- Conquered countries about which their conquerors still have to decide, and what defeated countries owe. Older games have none.
CREATE TABLE peace_conference (
    loser_id  TEXT    NOT NULL,
    victor_id TEXT    NOT NULL,
    ends_hour INTEGER NOT NULL,
    PRIMARY KEY (loser_id, victor_id)
) STRICT;

CREATE TABLE peace_conference_partner (
    loser_id   TEXT NOT NULL,
    victor_id  TEXT NOT NULL,
    country_id TEXT NOT NULL,
    PRIMARY KEY (loser_id, victor_id, country_id),
    FOREIGN KEY (loser_id, victor_id) REFERENCES peace_conference (loser_id, victor_id)
) STRICT;

CREATE TABLE peace_conference_province (
    loser_id    TEXT NOT NULL,
    victor_id   TEXT NOT NULL,
    province_id TEXT NOT NULL,
    PRIMARY KEY (loser_id, victor_id, province_id),
    FOREIGN KEY (loser_id, victor_id) REFERENCES peace_conference (loser_id, victor_id)
) STRICT;

CREATE TABLE peace_duty (
    country_id  TEXT    NOT NULL,
    to_id       TEXT    NOT NULL,
    percent     INTEGER NOT NULL,
    is_disarmed INTEGER NOT NULL,
    until_hour  INTEGER NOT NULL,
    PRIMARY KEY (country_id, to_id)
) STRICT;
