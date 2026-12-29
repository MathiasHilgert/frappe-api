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

A type that is kept whole in one JSON column has a converter to text marked `[JsonColumn]`, in Infrastructure. Its names
are the format, so none changes. Copy `StoredBatch`, in Translations.

A key between two tables of a tenant carries the tenant: PostgreSQL looks at a foreign key without row-level security, so by its
id alone a row could hang from the row of another business. The platform does it for each relationship of the model, and a test
finds the key that does not. `OnDelete(DeleteBehavior.SetNull)` would empty the tenant too, so it is refused: use `ClientSetNull`.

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
   Rows that whoever runs the platform writes are the exception: a migration inserts the first ones, once, and no
   `IReferenceData` touches them. Copy `LegalDocuments`, in Identity.
3. Retire a row that leaves the file; never delete it. Other modules keep its code.

A global table every business reads holds no personal data. No global table has a relationship to a tenant's entity or
shares its table with one: the model does not build. An id kept as a plain value is not seen, so never keep a tenant's
id in one. A tenant's row may point to a global one; deleting the global row is then refused, never cascaded. A row
every business reads says that a person wrote it, and never which one. The audit keeps who it was. Copy
`Material`, in `tests/Reference/Widgets`.

### People who belong to no business

Somebody who signs up exists before any business does. Their table is global and private: the application writes it,
only its module reads it, and it may hold personal data.

```csharp
builder.IsGlobal(GlobalAccess.Private);
builder.HasPersonalLookup(technician => technician.Email, isUnique: true); // one per person, in the whole platform
```

1. Add the table to `GlobalTables` in `PersistenceModelTests` as `Private`. Row-level security does not guard it, so
   the reviewer approves that its queries name the people they ask for, ten at most, and never search for them nor read
   them all.
2. Find a row by its value with `IPersonalLookup.HashInNoTenant`, which gives the same hash in every business. It is
   the hash of the exact text: the value object writes `Ana@` and `ana@` the same way, or they are two people.
3. SQL that reads a private row decrypts what it needs with `IPersonalReader`, and expects that it may not be readable.
   An entity decrypts its own.
4. A row every business reads never points to a private one, a private aggregate publishes only ids and what happened, and nothing
   private is cached.
5. A value refused because it is taken says that the person exists. A route anybody can call answers the same either way.

A private row says which person wrote it. Copy `Technician`, in `tests/Reference/Widgets`.

### The businesses themselves

A business has to be found before anybody works in it: whether it exists, whether it is open and who owns it are asked by
work of no business. Those tables of the module Businesses are global and private, and they are the only ones that name a
business: any other table that needs one is of that business, behind row-level security.

- `businesses.cards` repeats the name, the main type, the language and the address of the small logo of the profile, so a
  list and the language of a request do not enter each business to read them. It is written with the profile, in the same
  transaction.
- A route asks for the businesses of one person, never for a list of all. Only jobs and whoever runs the platform go
  through every business, by pages of ids, with `ITenantDirectory`.
- The language of a business is the one thing of these tables that is cached. It says nothing of a person.

### When a business is erased

The platform deletes every row that carries its tenant, in the tables of every module: a new one needs nothing. It goes by the
model, children first, and `show-business` says which module still keeps something. Three things are of the module:

- A global table that names a business: the module Businesses forgets its own in `IBusinessRepository.ForgetAsync`.
- What is kept anywhere else, such as a file. The module says so with `AddTenantPart("name")`, a job of its own asks
  `ITenantErasures` which tenants are due, and it answers once nothing is left. Copy `EraseTenants`, in `src/Modules/Audit`.
- What arrives late is deleted three days after, when every part does it again.

## What the audit will keep of it

Every aggregate the application writes is audited by itself. What is written of a field comes from its type, and the list
is `audit.verified.txt`: read its difference as what somebody will be able to see for years.

| The field is | The audit writes |
| --- | --- |
| A number, a date, an enum, a value object | Its value, before and after |
| `[Personal]` | That it changed |
| `[Secret]`: a hash, a token, a key. On the value object, or on the property | That it changed |
| A plain text, some bytes, or anything else nobody classified | That it changed, until it gets a value object or `[Auditable]` |
| `[NotAudited("why")]`, on the property or on the whole aggregate | Nothing |

What tells one part of an aggregate from another is written too, so it cannot be hidden: the model does not pass until it is a
value object or `[Auditable]`. A table that is no aggregate and no part of one is not audited, and says why.

The name of a thing is copied into each entry, because a year later the thing may be gone. It is the property called `Name`, or
the one marked `[AuditName]`.

Those values are read at `/audit-entries` by whoever holds `audit.entry.view_changes`, and the permission the aggregate
names: `[AuditReadBy("orders.order.view")]`, the one that shows the thing itself. Without it, reading the audit would be a way
around the permissions of the module, so an aggregate of a tenant always names it. The name of the thing asks only for that
second one: without it an entry says which thing it was by its id. The texts of the aggregate and
of each of its fields are in `<Module>AuditTexts.resx`: `resource.order`, `field.order.status`.

Each transaction that changes something leaves one entry with it, or neither is committed. It lives in `platform.audit_entries`, `platform.audit_targets` and `platform.audit_origins`: the
application adds to them and reads those of its tenant, and only the role `frappe_auditor` reads the rest. A new database gets
that role from `deploy/postgres/10-roles.sh`. One that existed before does not, and the Migrator stops and says so: whoever owns
the database creates it, once, with the statement in that file.

A refusal, a delicate read and a failure to come in change nothing, so each has a transaction of its own. A delicate read is
always written. The same refusal or failure repeated is written `Audit:Repetitions:First` times in each
`Audit:Repetitions:Window`, and one more entry says how many there were after those. Until then it waits in
`platform.audit_tallies`, encrypted, and only the number is in Valkey: when Valkey loses it, the entry says one at least and
`frappe.platform.audit.lost` counts the gap. One that cannot be told for two days, because no key reads it or PostgreSQL does
not take it, is given up and counted there too.

An entry also has the address and the device of the request, encrypted. A tenant reads only the device.

## Rules

- A table that becomes read-only loses a right, so it is a removal: do it in a later release, when nothing writes it.
- A Migrator older than a global table refuses the schema that holds it. To go back past the release that created
  one, drop the table first. The same holds for a table of the platform itself: going back past the release that
  created `platform.global_changes` means dropping it, and losing what it recorded. The tables of the audit are the
  same case.
- The old version of the code runs while the new one starts, so a release only adds. Remove a column in a later
  release, when nothing reads it. To rename one, add the new column, fill both, and remove the old one later.
- CI reads the SQL of every new migration with Squawk, and refuses drops, renames, new required columns without a
  default and statements that lock a table. The owner approves the removal of what nothing reads any more
  ([how](../guides/pull-requests.md#break-a-contract-on-purpose)).
- An index on a table that already exists is created without blocking writes: `builder.HasIndex(...)
  .IsCreatedConcurrently()`, in a migration of its own. If it fails, drop the invalid index it leaves before you run
  the Migrator again.
- A check on a table that already exists is added `NOT VALID`, and a later migration validates it: only that one reads the
  rows, and nobody waits for it. EF Core does not write it like that, so change the generated `AddCheckConstraint` to
  SQL. Copy `OwnershipTransfer` and `OwnershipTransferExpiry`, in Businesses.
- A foreign key on a table that already exists goes in several migrations: each index in its own, created concurrently; the key,
  `NOT VALID`; and its validation. Take out what EF Core writes to drop the key that was there: the model does not know it any
  more, so drop it by hand in a later release. Copy `LanguagesTenantIndex` and the three after it, in Translations.
- A migration that cannot get its lock in ten seconds fails, and its transaction changes nothing. Run the Migrator
  again.
- The streams of NATS are the same case: one that lets a message say when it expires never stops, so a release from before
  that cannot declare them again, and neither publishes nor consumes.
- A migration that was released is never edited. Add another one.
- A table with rows never changes between a tenant's, shared and private: its personal data is encrypted for whom it
  belongs to and could not be read again. Create another table and move the rows through the application.
- Only the Migrator host migrates. No other host has the rights.
