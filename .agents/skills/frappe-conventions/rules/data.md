# Data

Judgment rules for table design. Naming, prefixes, schemas, CHECKs, `xmin` and migration lint are checked by `DataModelTests`,
`DatabaseNamingTests` and squawk.

- DATA-08 · Lifecycle is status and instants; delete is a real delete
- DATA-12 · Third normal form; copies are documented; jsonb only for whole documents
- PERF-06 · Reads are explicit and one statement
- DATA-18 · A repository stays narrow
- UOW-10 · A concurrency conflict reruns the whole command or answers 409

## DATA-08 · Lifecycle is status and instants; delete is a real delete

- **Rule:** model a lifecycle with a status and the instants that move it (`revoked_at`); remove with a hard delete. No `deleted_at`, no
  `is_deleted`.
- **Why:** soft delete leaks into every query and every unique index, and keeps personal data no one may read.

## DATA-12 · Third normal form; copies are documented; jsonb only for whole documents

- **Rule:** design in 3NF. A copied or derived column says what it copies, which query needs it and who keeps it in sync. `jsonb` only for a
  document read and written whole; a field a query filters on is a column.
- **Why:** undocumented copies drift; filtering inside jsonb defeats indexes and constraints.

## PERF-06 · Reads are explicit and one statement

- **Rule:** an `I<Area>Queries` method is an `AsNoTracking` projection (`Select`) to the read model it returns; a complex read is
  one statement, not a loop of lookups; a child collection is loaded with its root, never one query per root. Reference data uses
  natural keys.
  Limits that guard secrets fail closed; limits against enumeration fail open. Adapters are tested against trimmed real vendor files.
- **Why:** the round-trip guard (PERF-11) catches the count, not the shape; these are the decisions behind a good count. A repository
  hides the query from the caller, so its shape is reviewed where it is written.
- **Aliases:** PERF-04, DATA-03, SEC-14, TEST-19.

## DATA-18 · A repository stays narrow

- **Rule:** a write repository has `FindAsync` by id (the whole aggregate) and `Add`. A new way to find a root for a command (by a natural
  key) is added only when a command needs it; anything a screen or a report needs goes to `I<Area>Queries` as a method named for that use.
  No `IQueryable`, no `Update`, no generic repository, no `GetWith…` variants that load part of an aggregate.
- **Why:** a repository that grows a method per caller becomes the shared dependency of every feature and loads aggregates half-built.
- **Bad:** `IOrderRepository.GetWithPaymentsAsync`, `IOrderRepository.GetOpenOrdersForDashboardAsync`.

## UOW-10 · A concurrency conflict reruns the whole command or answers 409

- **Rule:** on a `ConcurrencyConflictException` from the unit of work, never reload and commit again inside the handler. Either answer a conflict
  (409, or `412` when the client sent `If-Match`, HTTP-11), or rerun the whole command in a fresh scope so the aggregate is reloaded and
  its rules are checked again.
- **Why:** the rules were checked against state that no longer exists; saving again lets the waiter's line land on the order the cashier
  just closed.
