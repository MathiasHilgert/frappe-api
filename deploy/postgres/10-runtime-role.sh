# Runs once, when the data volume is created. The owner role is the image's own (POSTGRES_USER); this adds the
# role every runtime host connects as: it owns no table and cannot bypass row-level security.
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
  -v runtime_password="$FRAPPE_RUNTIME_PASSWORD" <<'SQL'
CREATE ROLE frappe_runtime LOGIN PASSWORD :'runtime_password' NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
SQL
