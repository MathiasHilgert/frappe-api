# Domain and use cases

Judgment rules for aggregates, value objects, errors and use cases. The closed `Error` kinds (DOM-02), sealed types and the project layout are
compiler or test checks that name their rule id.

- DOM-01 · Business failures are `Result` values, never exceptions
- DOM-04 · Error parameters are client-safe primitives without PII
- DOM-07 · Aggregates guard their own state
- DOM-08 · State changes raise past-tense domain events
- DOM-09 · Validate every input together and report every failure
- DOM-12 · Name how each invariant survives concurrency
- CQRS-01 · A use case is a command or a query
- CQRS-06 · A command returns only what its answer needs

## DOM-01 · Business failures are `Result` values, never exceptions

- **Rule:** a use case or aggregate that can fail for a business reason returns `Result<T>`. Throw only for bugs and infrastructure faults. A
  handler that expects an exception from a port (a lost race, a unique violation) turns it into a `Result` at that call.
- **Why:** exceptions as control flow hide the failure paths from the signature and get logged as incidents.
- **Good:** `return Error.RuleViolation(IdentityErrorCodes.CodeInvalid);`. **Bad:** `throw new OwnerNotActiveException();`.

## DOM-04 · Error parameters are client-safe primitives without PII

- **Rule:** error parameters are strings, numbers, booleans, dates or arrays of those, never personal data, secrets or entities.
- **Why:** parameters go to API clients as they are and errors get logged.
- **Good:** `("max", MaxLength)`. **Bad:** `("email", raw)`.

## DOM-07 · Aggregates guard their own state

- **Rule:** an aggregate has private setters, static factories and transitions that return `Result<Unit>` and raise their events. Its
  children are owned or complex types whose mutators are `internal` to the Domain project and are exposed as read-only collections; a child that
  needs its own identity across aggregates or its own lifecycle becomes its own aggregate. Data without behavior is a plain `*Row`, not an
  aggregate. Root-only `DbSet`s, the Domain project boundary and public setters or mutable collections on a domain type (DOM-10) are checked by
  tests; choosing the boundary is this card.
- **Why:** invariants hold only if nothing outside the aggregate can set its state; the Domain assembly boundary is
  what stops `order.Lines[0].Quantity = 0` in a handler.
- **Good:** `order.ChangeQuantity(lineId, 2)` with `public IReadOnlyList<OrderLine> Lines`. **Bad:** `public Guid Id { get; set; }` on an
  aggregate; a public `OrderLine.Quantity` setter.

## DOM-08 · State changes raise past-tense domain events

- **Rule:** a transition that changes state raises a past-tense event with the data a handler needs. Side effects react to the event, never
  follow the call in the handler.
- **Why:** side effects stay out of the aggregate and leave in the same save.
- **Bad:** a handler that calls the mailer after `ChangeOwnerEmail` instead of reacting to the event.

## DOM-09 · Validate every input together and report every failure

- **Rule:** when a request carries several inputs, validate all of them and return every error at once; stop early only when a later check
  depends on an earlier value.
- **Why:** a client fixing one field per round trip is a bad API.

## CQRS-01 · A use case is a command or a query

- **Rule:** a use case changes state (command, imperative name) or reads (query, `Get*`/`List*`/`Find*`), never both. Queries never write
  (CQRS-07, checked). A command finds its roots through their repositories, calls their behavior and commits once through the unit of work; a query
  asks `I<Area>Queries` for the response shape and never touches an aggregate or the unit of work.
- **Why:** intent and side effects are visible from the type.
- **Aliases:** CQRS-08.

## CQRS-06 · A command returns only what its answer needs

- **Rule:** a command returns `Unit`, the id it created, or the resource it just wrote when the HTTP contract answers with it. It never reads
  extra data to enrich the answer; anything else is a query.
- **Why:** commands stay cheap and their result cannot drift from what was committed.

## DOM-12 · Name how each invariant survives concurrency

- **Rule:** when you add an invariant, decide which mechanism keeps it true when two requests race, and test that race:
  - inside one aggregate: the aggregate's version (checked by UOW-04; a change to any child bumps the root);
  - uniqueness or "only one active" across aggregates: a database unique constraint or partial unique index, mapped to a `Result`
    (DOM-01);
  - other rules across aggregates of one module: an atomic SQL statement or a lock, in Infrastructure, with a reviewed reason;
  - across modules: an event-driven workflow with idempotent consumers and a compensation;
  - with an external provider (payments): the provider's idempotency key and a reconciliation.
- **Why:** each aggregate is consistent on its own; two transactions that touch different rows never conflict, so a check-then-insert
  passes in both.
- **Good:** `ux_orders_active_table ON orders (table_id) WHERE status = 'open'` for "one open order per table". **Bad:**
  `if (!await db.Orders.AnyAsync(o => o.TableId == id && o.Status == Open)) db.Orders.Add(...)` as the only guard.
