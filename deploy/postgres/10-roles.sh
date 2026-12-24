# Runs once, when the data volume is created. The owner role is the image's own (POSTGRES_USER); this adds the two that
# own no table and cannot bypass row-level security: the one every runtime host connects as, and the one that reads,
# seals and cleans the audit.
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
  -v runtime_password="$FRAPPE_RUNTIME_PASSWORD" -v auditor_password="$FRAPPE_AUDITOR_PASSWORD" <<'SQL'
CREATE ROLE frappe_runtime LOGIN PASSWORD :'runtime_password' NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
CREATE ROLE frappe_auditor LOGIN PASSWORD :'auditor_password' NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
SQL
