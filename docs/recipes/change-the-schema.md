# Change the schema

Change the aggregate and its configuration first. Then:

```sh
just migration add Orders ServedAt
```

The migration is the difference between the model and the last one; no database is needed. Tests apply it to a real
PostgreSQL.

## Then

1. Read the migration. Row-level security is not in it: the Migrator adds it to every table of a tenant.
2. Run the module's integration tests.
3. Run `just check`.

`dotnet run --project src/Tools/Frappe.Cli -- migration script Orders` prints the SQL the Migrator will run.

## Rules

- The old version of the code runs while the new one starts, so a release only adds. Remove a column in a later
  release, when nothing reads it. To rename one, add the new column, fill both, and remove the old one later.
- CI reads the SQL of every new migration with Squawk, and refuses drops, renames, new required columns without a
  default and statements that lock a table. The owner approves the removal of what nothing reads any more
  ([how](../guides/pull-requests.md#break-a-contract-on-purpose)).
- An index on a table that already exists is created without blocking writes: `builder.HasIndex(...)
  .IsCreatedConcurrently()`, in a migration of its own. If it fails, drop the invalid index it leaves before you run
  the Migrator again.
- A migration that cannot get its lock in ten seconds fails, and its transaction changes nothing. Run the Migrator
  again.
- A migration that was released is never edited. Add another one.
- Only the Migrator host migrates. No other host has the rights.
