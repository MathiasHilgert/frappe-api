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

CREATE INDEX IF NOT EXISTS ix_audit_entries_tenant ON platform.audit_entries (tenant_id, occurred_at DESC, id DESC);
CREATE INDEX IF NOT EXISTS ix_audit_entries_actor ON platform.audit_entries (actor_type, actor_id, occurred_at DESC);
CREATE INDEX IF NOT EXISTS ix_audit_entries_position ON platform.audit_entries (position);
CREATE INDEX IF NOT EXISTS ix_audit_targets_target ON platform.audit_targets (tenant_id, type, id, occurred_at DESC);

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

-- Creates the periods from now until so many months ahead, and says how many were missing. A period whose rows are in
-- the spare partition already stays there: they are kept and found, and only their end is another one.
CREATE OR REPLACE FUNCTION platform.audit_add_periods(months integer) RETURNS integer
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog SET lock_timeout = '2s' AS $$
DECLARE
    this_month date := date_trunc('month', now() AT TIME ZONE 'UTC')::date;
    this_week date := date_trunc('week', now() AT TIME ZONE 'UTC')::date;
    last_month date := (this_month + make_interval(months => months))::date;
    missing record;
    added integer := 0;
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
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog SET lock_timeout = '2s' AS $$
DECLARE
    ends timestamptz;
    suffix text;
BEGIN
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

    IF branch IN ('address', 'device') THEN
        IF to_regclass(format('platform.%I', 'audit_origins_' || suffix)) IS NULL THEN
            RETURN false;
        END IF;

        EXECUTE format('DROP TABLE platform.%I', 'audit_origins_' || suffix);
        RETURN true;
    END IF;

    IF to_regclass(format('platform.%I', 'audit_entries_' || suffix)) IS NULL THEN
        RETURN false;
    END IF;

    -- What points to an entry goes first, or the reference between them refuses.
    EXECUTE format('DROP TABLE platform.%I', 'audit_targets_' || suffix);
    EXECUTE format('ALTER TABLE platform.%I DETACH PARTITION platform.%I', 'audit_entries_' || branch, 'audit_entries_' || suffix);
    EXECUTE format('DROP TABLE platform.%I', 'audit_entries_' || suffix);
    RETURN true;
END;
$$;

-- Empties what is personal in every entry of an actor, and says in how many. What they did stays, with their id.
CREATE OR REPLACE FUNCTION platform.audit_erase_actor(erased_type text, erased_id text) RETURNS bigint
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog AS $$
DECLARE
    emptied bigint;
BEGIN
    DELETE FROM platform.audit_origins AS origin USING platform.audit_entries AS entry
    WHERE entry.actor_type = erased_type AND entry.actor_id = erased_id
      AND origin.occurred_at = entry.occurred_at AND origin.entry_id = entry.id;
    UPDATE platform.audit_entries SET actor_name = NULL, actor_name_salt = NULL, reason = NULL, reason_salt = NULL
    WHERE actor_type = erased_type AND actor_id = erased_id;
    GET DIAGNOSTICS emptied = ROW_COUNT;
    RETURN emptied;
END;
$$;
