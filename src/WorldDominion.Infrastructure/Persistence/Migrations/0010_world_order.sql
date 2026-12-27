-- How countries deal with each other once the plans of the scenario are used up. No row means that they have nothing but these plans.
CREATE TABLE world_order (
    id           INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    from_hour    INTEGER NOT NULL,
    great_powers INTEGER NOT NULL
) STRICT;
