-- The audit: who did what, when and to what, for every module and knowing none. Every statement is safe to run again.
-- What must go together with a row, its policies and rights, is in AuditSchema.cs.

-- One entry per transaction that changed something, and per delicate read, refusal and sign-in.
CREATE TABLE IF NOT EXISTS platform.audit_entries (
    -- How long it is kept: 'activity' are changes and delicate reads, 'access' refusals and sessions.
    stream text NOT NULL,
    occurred_at timestamptz NOT NULL,
    id uuid NOT NULL,
    kind text NOT NULL,
    result text NOT NULL,
    tenant_id uuid NULL,
    module text NULL,
    action text NOT NULL,
    operation_id uuid NOT NULL,
    correlation_id text NULL,
    session_id text NULL,
    actor_type text NOT NULL,
    actor_id text NULL,
    initiator_type text NULL,
    initiator_id text NULL,
    repeated integer NOT NULL DEFAULT 1,
    -- The transaction that wrote it. A seal covers what is older than the oldest one still running, never a clock.
    position xid8 NOT NULL DEFAULT pg_current_xact_id(),
    -- What may be emptied. The proof, a salted digest of the text, stays: without the salt it tells nothing.
    actor_name text NULL,
    actor_name_salt bytea NULL,
    actor_name_proof bytea NULL,
    reason text NULL,
    reason_salt bytea NULL,
    reason_proof bytea NULL,
    address_proof bytea NULL,
    device_proof bytea NULL,
    CONSTRAINT pk_audit_entries PRIMARY KEY (stream, occurred_at, id)
) PARTITION BY LIST (stream);

-- Each thing the entry touched, with its fields before and after.
CREATE TABLE IF NOT EXISTS platform.audit_targets (
    stream text NOT NULL,
    occurred_at timestamptz NOT NULL,
    entry_id uuid NOT NULL,
    ordinal integer NOT NULL,
    tenant_id uuid NULL,
    type text NOT NULL,
    id text NOT NULL,
    name text NULL,
    change text NULL,
    fields jsonb NULL,
    CONSTRAINT pk_audit_targets PRIMARY KEY (stream, occurred_at, entry_id, ordinal),
    CONSTRAINT fk_audit_targets_entry FOREIGN KEY (stream, occurred_at, entry_id) REFERENCES platform.audit_entries
) PARTITION BY LIST (stream);

-- What may be emptied of a thing, proved like a name: the digest of its name and its fields goes on saying what they were.
-- What was written before has none, and the seal covers its text.
-- Asked for first: ADD COLUMN IF NOT EXISTS stops everybody who reads or writes the table, and looks afterwards.
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT FROM pg_attribute
        WHERE attrelid = 'platform.audit_targets'::regclass AND attname = 'content_proof' AND NOT attisdropped
    ) THEN
        ALTER TABLE platform.audit_targets ADD COLUMN content_salt bytea NULL, ADD COLUMN content_proof bytea NULL;
    END IF;
END;
$$;

-- Where it was done from. Each part is over before the entry is, so it is apart and points to it with no foreign key.
CREATE TABLE IF NOT EXISTS platform.audit_origins (
    part text NOT NULL,
    occurred_at timestamptz NOT NULL,
    entry_id uuid NOT NULL,
    tenant_id uuid NULL,
    value text NOT NULL,
    salt bytea NOT NULL,
    CONSTRAINT pk_audit_origins PRIMARY KEY (part, occurred_at, entry_id)
) PARTITION BY LIST (part);

-- The application writes the moment, and a job has to read it: one no clock says would stop it for ever.
DO $$
DECLARE
    store text;
BEGIN
    FOREACH store IN ARRAY ARRAY['audit_entries', 'audit_origins'] LOOP
        IF NOT EXISTS (SELECT FROM pg_constraint WHERE conrelid = ('platform.' || store)::regclass AND conname = 'ck_' || store || '_occurred_at') THEN
            EXECUTE format('ALTER TABLE platform.%I ADD CONSTRAINT %I CHECK (occurred_at >= %L AND occurred_at < %L)', store, 'ck_' || store || '_occurred_at', '2000-01-01 00:00:00+00', '2200-01-01 00:00:00+00');
        END IF;
    END LOOP;
END;
$$;

-- What proves that the entries are as they were: one text for each hour, signed with a key the database never sees, and a copy
-- of each outside. Only the auditor adds to it, and the application has no right on it.
CREATE TABLE IF NOT EXISTS platform.audit_seals (
    run bigint NOT NULL,
    text text NOT NULL,
    signature text NOT NULL,
    CONSTRAINT pk_audit_seals PRIMARY KEY (run)
);

-- The periods that ended, each signed with the same key by what ended it and written in the transaction that did. That a month
-- is not there is explained by this and by nothing else.
CREATE TABLE IF NOT EXISTS platform.audit_ended (
    branch text NOT NULL,
    starts date NOT NULL,
    signature text NOT NULL,
    CONSTRAINT pk_audit_ended PRIMARY KEY (branch, starts)
);

-- Asked for before it is made: CREATE INDEX IF NOT EXISTS stops every write to the table first, and looks afterwards.
DO $$
DECLARE
    missing record;
BEGIN
    FOR missing IN
        SELECT * FROM (VALUES
            ('ix_audit_entries_tenant', 'audit_entries (tenant_id, occurred_at DESC, id DESC)'),
            ('ix_audit_entries_actor', 'audit_entries (actor_type, actor_id, tenant_id, occurred_at DESC, id DESC)'),
            ('ix_audit_entries_initiator', 'audit_entries (initiator_type, initiator_id, tenant_id, occurred_at DESC, id DESC)'),
            ('ix_audit_entries_operation', 'audit_entries (operation_id)'),
            ('ix_audit_entries_position', 'audit_entries (position)'),
            -- What an older key protects is found at once, and most days there is none.
            ('ix_audit_entries_key', 'audit_entries (split_part(coalesce(actor_name, reason), '':'', 1))'),
            ('ix_audit_origins_key', 'audit_origins (split_part(value, '':'', 1))'),
            ('ix_audit_targets_target', 'audit_targets (tenant_id, type, id, occurred_at DESC)')
        ) AS wanted (name, columns)
        WHERE to_regclass('platform.' || wanted.name) IS NULL
    LOOP
        EXECUTE format('CREATE INDEX %I ON platform.%s', missing.name, missing.columns);
    END LOOP;
END;
$$;

DO $$
DECLARE
    parent text;
    branch text;
BEGIN
    FOREACH parent IN ARRAY ARRAY['audit_entries', 'audit_targets'] LOOP
        FOREACH branch IN ARRAY ARRAY['activity', 'access'] LOOP
            EXECUTE format('CREATE TABLE IF NOT EXISTS platform.%1$I PARTITION OF platform.%2$I FOR VALUES IN (%3$L) PARTITION BY RANGE (occurred_at)', parent || '_' || branch, parent, branch);
            EXECUTE format('CREATE TABLE IF NOT EXISTS platform.%1$I PARTITION OF platform.%2$I DEFAULT', parent || '_' || branch || '_rest', parent || '_' || branch);
        END LOOP;
    END LOOP;
    FOREACH branch IN ARRAY ARRAY['address', 'device'] LOOP
        EXECUTE format('CREATE TABLE IF NOT EXISTS platform.%1$I PARTITION OF platform.audit_origins FOR VALUES IN (%2$L) PARTITION BY RANGE (occurred_at)', 'audit_origins_' || branch, branch);
        EXECUTE format('CREATE TABLE IF NOT EXISTS platform.%1$I PARTITION OF platform.%2$I DEFAULT', 'audit_origins_' || branch || '_rest', 'audit_origins_' || branch);
    END LOOP;
END;
$$;

-- The functions run as the owner. Their search path names pg_temp and names it last: left out, it is searched first, and
-- a type somebody makes there with the name of one used here would run what they want as the owner.

-- Takes every table of the audit for itself, and cancels nobody. It waits for the entries with nothing in its hands: whoever
-- writes starts there, and so does every query of the platform, so once they are given the rest is free. A query somebody
-- types may name another table first and hold it while it waits for the entries. The rest is therefore waited for a moment
-- only, much less than the second PostgreSQL lets pass before it cancels somebody, and then all is given back and asked again.
-- Whoever writes waits behind it, so it asks for a moment and leaves them alone for four: with a query that lasts for hours
-- they go on, and this gives up.
CREATE OR REPLACE FUNCTION platform.audit_take_all() RETURNS void
LANGUAGE plpgsql SET search_path = pg_catalog, pg_temp SET lock_timeout = '2s' AS $$
BEGIN
    FOR attempt IN 1..50 LOOP
        BEGIN
            PERFORM set_config('lock_timeout', '200ms', true);
            LOCK TABLE platform.audit_entries IN ACCESS EXCLUSIVE MODE;
            PERFORM set_config('lock_timeout', '100ms', true);
            LOCK TABLE platform.audit_targets, platform.audit_origins IN ACCESS EXCLUSIVE MODE;
            RETURN;
        EXCEPTION WHEN lock_not_available THEN
            PERFORM pg_sleep(0.8);
        END;
    END LOOP;
    RAISE lock_not_available USING MESSAGE = 'The audit is in use without a pause: its periods are left for the next run.';
END;
$$;

-- Creates the periods from now until so many months ahead, and says how many were missing. A period whose rows are in
-- the spare partition already stays there: they are kept and found, and only their end is another one.
CREATE OR REPLACE FUNCTION platform.audit_add_periods(months integer) RETURNS integer
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp SET lock_timeout = '2s' AS $$
DECLARE
    this_month date := date_trunc('month', now() AT TIME ZONE 'UTC')::date;
    this_week date := date_trunc('week', now() AT TIME ZONE 'UTC')::date;
    last_month date := (this_month + make_interval(months => months))::date;
    missing record;
    added integer := 0;
    locked boolean := false;
BEGIN
    IF months NOT BETWEEN 0 AND 24 THEN
        RAISE EXCEPTION 'The audit prepares from 0 to 24 months, not %.', months;
    END IF;

    FOR missing IN
        SELECT branch, branch || '_' || to_char(starts, 'YYYYMM') AS name, starts::date AS starts, (starts + interval '1 month')::date AS ends
        FROM unnest(ARRAY['audit_entries_activity', 'audit_entries_access', 'audit_targets_activity', 'audit_targets_access', 'audit_origins_device']) AS branch,
             generate_series(this_month::timestamp, last_month::timestamp, interval '1 month') AS starts
        UNION ALL
        SELECT 'audit_origins_address', 'audit_origins_address_' || to_char(starts, 'YYYYMMDD'), starts::date, (starts + interval '7 days')::date
        FROM generate_series(this_week::timestamp, (last_month + interval '1 month')::timestamp, interval '7 days') AS starts
        ORDER BY 1, 3
    LOOP
        CONTINUE WHEN to_regclass(format('platform.%I', missing.name)) IS NOT NULL;
        -- An entry and what it touched are in the same place, or neither could end: when the entries of a month stay in the
        -- spare partition, so does the rest of it. They come before by name.
        CONTINUE WHEN missing.branch LIKE 'audit_targets_%'
            AND to_regclass(format('platform.%I', replace(missing.name, 'audit_targets_', 'audit_entries_'))) IS NULL;
        IF NOT locked THEN
            PERFORM platform.audit_take_all();
            locked := true;
            -- Somebody may have made it while this waited.
            CONTINUE WHEN to_regclass(format('platform.%I', missing.name)) IS NOT NULL;
        END IF;

        BEGIN
            EXECUTE format('CREATE TABLE platform.%I PARTITION OF platform.%I FOR VALUES FROM (%L) TO (%L)', missing.name, missing.branch, missing.starts || ' 00:00:00+00', missing.ends || ' 00:00:00+00');
            added := added + 1;
        EXCEPTION WHEN check_violation THEN
            RAISE WARNING 'The period % stays in the spare partition: it holds rows of it.', missing.name;
        END;
    END LOOP;
    RETURN added;
END;
$$;

-- Ends one period that is over, and says whether there was anything of it, in its own partition or in the spare one. Nothing
-- younger than thirty days is dropped, whoever asks. It keeps the signature that says so: with none, a seal misses the period.
DROP FUNCTION IF EXISTS platform.audit_drop_period(text, date);
CREATE OR REPLACE FUNCTION platform.audit_drop_period(branch text, starts date, proof text DEFAULT NULL) RETURNS boolean
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp SET lock_timeout = '2s' AS $$
DECLARE
    begins timestamptz;
    ends timestamptz;
    suffix text;
    spare bigint;
BEGIN
    -- The name of a period says no era: one before Christ would have the name of one of today. The first week of addresses there
    -- may be begins the year before the first entry.
    IF starts < date '1999-12-27' THEN
        RAISE EXCEPTION 'The audit has no period of %.', starts;
    END IF;

    IF branch = 'address' THEN
        begins := date_trunc('week', starts::timestamp) AT TIME ZONE 'UTC';
        ends := (date_trunc('week', starts::timestamp) + interval '7 days') AT TIME ZONE 'UTC';
        suffix := branch || '_' || to_char(starts, 'YYYYMMDD');
    ELSIF branch IN ('activity', 'access', 'device') THEN
        begins := date_trunc('month', starts::timestamp) AT TIME ZONE 'UTC';
        ends := (date_trunc('month', starts::timestamp) + interval '1 month') AT TIME ZONE 'UTC';
        suffix := branch || '_' || to_char(starts, 'YYYYMM');
    ELSE
        RAISE EXCEPTION 'The audit has no branch %.', branch;
    END IF;

    IF ends > now() - interval '30 days' THEN
        RAISE EXCEPTION 'The period % of % ended less than thirty days ago: it is not dropped.', starts, branch;
    END IF;

    PERFORM platform.audit_take_all();
    IF proof IS NOT NULL THEN
        INSERT INTO platform.audit_ended VALUES (branch, starts, proof)
        ON CONFLICT ON CONSTRAINT pk_audit_ended DO UPDATE SET signature = excluded.signature;
    END IF;

    IF branch IN ('address', 'device') THEN
        EXECUTE format('DELETE FROM platform.%I WHERE part = $1 AND occurred_at >= $2 AND occurred_at < $3', 'audit_origins_' || branch || '_rest') USING branch, begins, ends;
        GET DIAGNOSTICS spare = ROW_COUNT;
        IF to_regclass(format('platform.%I', 'audit_origins_' || suffix)) IS NULL THEN
            RETURN spare > 0;
        END IF;

        EXECUTE format('DROP TABLE platform.%I', 'audit_origins_' || suffix);
        RETURN true;
    END IF;

    -- What points to an entry goes first, or the reference between them refuses. It may be the only one there is.
    EXECUTE format('DROP TABLE IF EXISTS platform.%I', 'audit_targets_' || suffix);
    EXECUTE format('DELETE FROM platform.%I WHERE stream = $1 AND occurred_at >= $2 AND occurred_at < $3', 'audit_targets_' || branch || '_rest') USING branch, begins, ends;
    EXECUTE format('DELETE FROM platform.%I WHERE stream = $1 AND occurred_at >= $2 AND occurred_at < $3', 'audit_entries_' || branch || '_rest') USING branch, begins, ends;
    GET DIAGNOSTICS spare = ROW_COUNT;
    IF to_regclass(format('platform.%I', 'audit_entries_' || suffix)) IS NULL THEN
        RETURN spare > 0;
    END IF;

    EXECUTE format('ALTER TABLE platform.%I DETACH PARTITION platform.%I', 'audit_entries_' || branch, 'audit_entries_' || suffix);
    EXECUTE format('DROP TABLE platform.%I', 'audit_entries_' || suffix);
    RETURN true;
END;
$$;

-- The periods of what is in the spare partitions, which are empty unless nobody made room in time. Only the owner reaches a
-- partition by its name, and through its parent every other one would be read.
CREATE OR REPLACE FUNCTION platform.audit_spare_periods() RETURNS TABLE (branch text, starts date)
LANGUAGE sql STABLE SECURITY DEFINER SET search_path = pg_catalog, pg_temp AS $$
    SELECT DISTINCT 'activity', date_trunc('month', occurred_at AT TIME ZONE 'UTC')::date FROM platform.audit_entries_activity_rest
    UNION ALL
    SELECT DISTINCT 'access', date_trunc('month', occurred_at AT TIME ZONE 'UTC')::date FROM platform.audit_entries_access_rest
    UNION ALL
    SELECT DISTINCT 'address', date_trunc('week', occurred_at AT TIME ZONE 'UTC')::date FROM platform.audit_origins_address_rest
    UNION ALL
    SELECT DISTINCT 'device', date_trunc('month', occurred_at AT TIME ZONE 'UTC')::date FROM platform.audit_origins_device_rest
$$;

-- Empties what is personal in every entry of an actor, and says how many are theirs. What they did stays, with their id.
-- Where somebody nobody knows tried something on what has the id of a person, such as to enter their account, goes too: it
-- is more likely than not where they were. Only an id that is of one thing in the world says so. It is one statement, so an entry
-- that is written meanwhile is left whole and not by halves.
CREATE OR REPLACE FUNCTION platform.audit_erase_actor(erased_type text, erased_id text) RETURNS bigint
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp AS $$
DECLARE
    emptied bigint;
BEGIN
    WITH theirs AS MATERIALIZED (
        SELECT entry.stream, entry.occurred_at, entry.id FROM platform.audit_entries AS entry
        WHERE entry.actor_type = erased_type AND entry.actor_id = erased_id
    ), tried AS MATERIALIZED (
        SELECT entry.occurred_at, entry.id
        FROM platform.audit_entries AS entry JOIN platform.audit_targets AS target
          ON target.stream = entry.stream AND target.occurred_at = entry.occurred_at AND target.entry_id = entry.id
        WHERE target.stream = 'access' AND target.id = erased_id AND entry.actor_type = 'anonymous' AND erased_type = 'person'
          AND erased_id ~* '^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$'
    ), gone AS (
        DELETE FROM platform.audit_origins AS origin
        USING (SELECT occurred_at, id FROM theirs UNION SELECT occurred_at, id FROM tried) AS entry
        WHERE origin.occurred_at = entry.occurred_at AND origin.entry_id = entry.id
    )
    UPDATE platform.audit_entries AS entry
    SET actor_name = NULL, actor_name_salt = NULL, reason = NULL, reason_salt = NULL
    FROM theirs
    WHERE entry.stream = theirs.stream AND entry.occurred_at = theirs.occurred_at AND entry.id = theirs.id;
    GET DIAGNOSTICS emptied = ROW_COUNT;
    RETURN emptied;
END;
$$;

-- Empties what a tenant said of itself and who worked in it: names, reasons, where they were, and what each thing was called
-- and had. What was done stays, with its ids, and so does who of the platform came in and why. What was written with no proof
-- of its content is left as it is: its seal covers the text. It says how many entries are of the tenant.
CREATE OR REPLACE FUNCTION platform.audit_erase_tenant(erased uuid) RETURNS bigint
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp AS $$
DECLARE
    theirs bigint;
BEGIN
    -- Where they were is found by their entries: it has no index of its own by tenant, and is of every business.
    WITH entries AS MATERIALIZED (
        SELECT entry.occurred_at, entry.id FROM platform.audit_entries AS entry WHERE entry.tenant_id = erased
    ), gone AS (
        DELETE FROM platform.audit_origins AS origin USING entries AS entry
        WHERE origin.occurred_at = entry.occurred_at AND origin.entry_id = entry.id
    )
    SELECT count(*) INTO theirs FROM entries;
    UPDATE platform.audit_entries AS entry
    SET actor_name = NULL, actor_name_salt = NULL, reason = NULL, reason_salt = NULL
    WHERE entry.tenant_id = erased AND entry.actor_type <> 'operator'
      AND (entry.actor_name IS NOT NULL OR entry.reason IS NOT NULL);
    UPDATE platform.audit_targets AS target SET name = NULL, fields = NULL, content_salt = NULL
    WHERE target.tenant_id = erased AND target.content_salt IS NOT NULL;
    RETURN theirs;
END;
$$;

-- Protects again with another key what is encrypted, and says how many. It changes the ciphertext and nothing else: one that
-- is not what the caller read, because somebody was erased meanwhile, stays as it is. A value that says something else is
-- found by its proof, which nobody changes. What somebody else holds is left for later: whoever waits for a row while they
-- hold others may be waited for.
CREATE OR REPLACE FUNCTION platform.audit_renew_entries(streams text[], moments timestamptz[], ids uuid[], names text[], new_names text[], reasons text[], new_reasons text[]) RETURNS bigint
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp AS $$
DECLARE
    renewed bigint;
BEGIN
    WITH free AS MATERIALIZED (
        SELECT entry.stream, entry.occurred_at, entry.id, wanted.new_name, wanted.new_reason
        FROM platform.audit_entries AS entry
        JOIN unnest(streams, moments, ids, names, new_names, reasons, new_reasons) AS wanted (stream, occurred_at, id, name, new_name, reason, new_reason)
          ON entry.stream = wanted.stream AND entry.occurred_at = wanted.occurred_at AND entry.id = wanted.id
        WHERE entry.actor_name IS NOT DISTINCT FROM wanted.name AND entry.reason IS NOT DISTINCT FROM wanted.reason
          AND (entry.actor_name IS NULL) = (wanted.new_name IS NULL) AND (entry.reason IS NULL) = (wanted.new_reason IS NULL)
        FOR UPDATE OF entry SKIP LOCKED
    )
    UPDATE platform.audit_entries AS entry SET actor_name = free.new_name, reason = free.new_reason
    FROM free WHERE entry.stream = free.stream AND entry.occurred_at = free.occurred_at AND entry.id = free.id;
    GET DIAGNOSTICS renewed = ROW_COUNT;
    RETURN renewed;
END;
$$;

CREATE OR REPLACE FUNCTION platform.audit_renew_origins(parts text[], moments timestamptz[], ids uuid[], origins text[], new_origins text[]) RETURNS bigint
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp AS $$
DECLARE
    renewed bigint;
BEGIN
    WITH free AS MATERIALIZED (
        SELECT origin.part, origin.occurred_at, origin.entry_id, wanted.new_value
        FROM platform.audit_origins AS origin
        JOIN unnest(parts, moments, ids, origins, new_origins) AS wanted (part, occurred_at, id, value, new_value)
          ON origin.part = wanted.part AND origin.occurred_at = wanted.occurred_at AND origin.entry_id = wanted.id
        WHERE origin.value = wanted.value AND wanted.new_value IS NOT NULL
        FOR UPDATE OF origin SKIP LOCKED
    )
    UPDATE platform.audit_origins AS origin SET value = free.new_value
    FROM free WHERE origin.part = free.part AND origin.occurred_at = free.occurred_at AND origin.entry_id = free.entry_id;
    GET DIAGNOSTICS renewed = ROW_COUNT;
    RETURN renewed;
END;
$$;

-- For a database that was restored from a dump: what it brought says transactions this one has not reached, and is moved
-- before all of them. It touches nothing that was written here, so it cannot take an entry out of the seal that covers it.
CREATE OR REPLACE FUNCTION platform.audit_bring_back(next xid8) RETURNS bigint
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp AS $$
DECLARE
    moved bigint;
BEGIN
    IF next < pg_snapshot_xmax(pg_current_snapshot()) THEN
        RAISE EXCEPTION 'The transactions of this database are past % already.', next;
    END IF;

    UPDATE platform.audit_entries SET position = '1' WHERE position >= next;
    GET DIAGNOSTICS moved = ROW_COUNT;
    RETURN moved;
END;
$$;
