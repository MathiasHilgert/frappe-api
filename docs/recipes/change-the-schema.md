# Change the schema

Change the aggregate and its configuration first. Then:

```sh
just migration add Orders ServedAt
```

The migration is the difference between the model and the last one; no database is needed. Tests apply it to a real
PostgreSQL.

## Then

1. Read the migration. Row-level security and rights are not in it: the Migrator adds them.
2. Run the module's integration tests.
3. Run `just check`.

`dotnet run --project src/Tools/Frappe.Cli -- migration script Orders` prints the SQL of the migrations. The Migrator then adds the policies and
the rights, and loads the data.

## Data that belongs to no business

A catalogue everyone reads, such as countries, is declared global in its configuration. Every other table belongs to
the tenant of the unit of work.

```csharp
builder.IsGlobal(GlobalAccess.ReadOnly); // ReadWrite when the application itself keeps it up to date
```

1. Add the table to `GlobalTables` in `PersistenceModelTests`. The line is what the reviewer approves: the same rows are
   shown to every business.
2. Ship the rows of a read-only table in a reviewed file, with an `IReferenceData<TContext>` that brings the table to
   what the file says. The Migrator runs it every time, after the migrations, and saves all of it or nothing.
3. Retire a row that leaves the file; never delete it. Other modules keep its code.

A global table holds no personal data, has no relationship to a tenant's entity and shares its table with none: the
model does not build. An id kept as a plain value is not seen, so never keep a tenant's id in one. A tenant's row may
point to a global one; deleting the global row is then refused, never cascaded. A global row a person wrote says
that a person did, and never which one: every business reads it. Who it was is kept in `platform.global_changes`,
which the application adds to and never reads: whoever runs the platform does. Copy `Material`, in
`tests/Reference/Widgets`.

## Rules

- A table that becomes read-only loses a right, so it is a removal: do it in a later release, when nothing writes it.
- A Migrator older than a global table refuses the schema that holds it. To go back past the release that created
  one, drop the table first. The same holds for a table of the platform itself: going back past the release that
  created `platform.global_changes` means dropping it, and losing what it recorded.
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
