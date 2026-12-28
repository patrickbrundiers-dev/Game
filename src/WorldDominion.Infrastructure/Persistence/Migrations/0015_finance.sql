-- Rules for debts and economic crises. The scenario is imported again, because older files do not tell.
CREATE TABLE finance_rules (
    id                 INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    base_interest      INTEGER NOT NULL,
    debt_interest      INTEGER NOT NULL,
    crisis_interest    INTEGER NOT NULL,
    credit_percent     INTEGER NOT NULL,
    bankruptcy_percent INTEGER NOT NULL,
    crisis_loss        INTEGER NOT NULL,
    crisis_chance      INTEGER NOT NULL
) STRICT;

CREATE TABLE finance_start (
    country_id   TEXT    NOT NULL PRIMARY KEY REFERENCES country (id),
    debt_percent INTEGER NOT NULL,
    crisis       INTEGER NOT NULL
) STRICT;

DELETE FROM metadata WHERE key = 'scenario.checksum';
