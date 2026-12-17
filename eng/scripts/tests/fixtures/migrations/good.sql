START TRANSACTION;
CREATE TABLE samples.samples (
    id uuid NOT NULL,
    name character varying(64) NOT NULL,
    CONSTRAINT pk_samples PRIMARY KEY (id)
);
CREATE INDEX ix_samples_name ON samples.samples (name);
ALTER TABLE samples.orders ADD note text;
COMMIT;
