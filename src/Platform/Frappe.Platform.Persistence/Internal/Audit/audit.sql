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
CREATE OR REPLACE FUNCTION platform.audit_take_all() RETURNS void
LANGUAGE plpgsql SET search_path = pg_catalog, pg_temp SET lock_timeout = '2s' AS $$
BEGIN
    FOR attempt IN 1..50 LOOP
        BEGIN
            PERFORM set_config('lock_timeout', '2s', true);
            LOCK TABLE platform.audit_entries IN ACCESS EXCLUSIVE MODE;
            PERFORM set_config('lock_timeout', '100ms', true);
            LOCK TABLE platform.audit_targets, platform.audit_origins IN ACCESS EXCLUSIVE MODE;
            RETURN;
        EXCEPTION WHEN lock_not_available THEN
            PERFORM pg_sleep(0.02);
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

-- Drops one period that is over, and says whether it was there. Nothing younger than thirty days is dropped, whoever asks.
CREATE OR REPLACE FUNCTION platform.audit_drop_period(branch text, starts date) RETURNS boolean
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp SET lock_timeout = '2s' AS $$
DECLARE
    ends timestamptz;
    suffix text;
BEGIN
    -- The name of a period says no era: one before Christ would have the name of one of today.
    IF starts < date '2000-01-01' THEN
        RAISE EXCEPTION 'The audit has no period of %.', starts;
    END IF;

    IF branch = 'address' THEN
        ends := (starts + 7)::timestamp AT TIME ZONE 'UTC';
        suffix := branch || '_' || to_char(starts, 'YYYYMMDD');
    ELSIF branch IN ('activity', 'access', 'device') THEN
        ends := (starts + interval '1 month') AT TIME ZONE 'UTC';
        suffix := branch || '_' || to_char(starts, 'YYYYMM');
    ELSE
        RAISE EXCEPTION 'The audit has no branch %.', branch;
    END IF;

    IF ends > now() - interval '30 days' THEN
        RAISE EXCEPTION 'The period % of % ended less than thirty days ago: it is not dropped.', starts, branch;
    END IF;

    PERFORM platform.audit_take_all();
    IF branch IN ('address', 'device') THEN
        IF to_regclass(format('platform.%I', 'audit_origins_' || suffix)) IS NULL THEN
            RETURN false;
        END IF;

        EXECUTE format('DROP TABLE platform.%I', 'audit_origins_' || suffix);
        RETURN true;
    END IF;

    -- What points to an entry goes first, or the reference between them refuses. It may be the only one there is.
    EXECUTE format('DROP TABLE IF EXISTS platform.%I', 'audit_targets_' || suffix);
    IF to_regclass(format('platform.%I', 'audit_entries_' || suffix)) IS NULL THEN
        RETURN false;
    END IF;

    EXECUTE format('ALTER TABLE platform.%I DETACH PARTITION platform.%I', 'audit_entries_' || branch, 'audit_entries_' || suffix);
    EXECUTE format('DROP TABLE platform.%I', 'audit_entries_' || suffix);
    RETURN true;
END;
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
