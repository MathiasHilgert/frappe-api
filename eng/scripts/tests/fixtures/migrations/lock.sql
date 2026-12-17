START TRANSACTION;
CREATE INDEX ix_samples_name ON samples.samples (name);
COMMIT;
