-- Debts and economic crises. In older games nobody has debts, and no country is in a crisis.
ALTER TABLE economy ADD COLUMN debt INTEGER NOT NULL DEFAULT 0;
ALTER TABLE economy ADD COLUMN borrows_when_short INTEGER NOT NULL DEFAULT 0;
ALTER TABLE economy ADD COLUMN no_credit_until_hour INTEGER;
ALTER TABLE economy ADD COLUMN crisis INTEGER NOT NULL DEFAULT 0;
ALTER TABLE economy ADD COLUMN crisis_peak INTEGER NOT NULL DEFAULT 0;
ALTER TABLE economy ADD COLUMN crisis_policy TEXT NOT NULL DEFAULT 'None';
ALTER TABLE economy ADD COLUMN last_crisis_hour INTEGER;
