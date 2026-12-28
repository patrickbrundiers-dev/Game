-- Help for one side in a war or for a movement, and divisions that fight as volunteers for another country.
ALTER TABLE division ADD COLUMN origin_id TEXT;

CREATE TABLE foreign_support (
    supporter_id  TEXT    NOT NULL,
    recipient_id  TEXT    NOT NULL,
    since_hour    INTEGER NOT NULL,
    money_percent INTEGER NOT NULL,
    arms_percent  INTEGER NOT NULL,
    tension       INTEGER NOT NULL,
    money         INTEGER NOT NULL,
    arms          INTEGER NOT NULL,
    PRIMARY KEY (supporter_id, recipient_id)
) STRICT;
