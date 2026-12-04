# Boundaries

Judgment rules for where code lives and how modules talk. Which project may reference which is checked by the architecture tests
(`Frappe.Architecture.Tests`) and the build; their failures name the rule id. Here is the part a test cannot decide.

- CRIT-01 · Create a module only for a bounded context of its own
- CRIT-02 · Extract to platform on the second real use, without business rules
- CRIT-03 · Add a dependency only when it passes the dependency checklist
- CRIT-04 · The request does only what the client waits for
- CRIT-06 · Ask with a query port, react with an event
- EVT-22 · Payload = the fact + the state that changed
- UOW-08 · Nothing external inside the transaction
- CACHE-02 · Cache only by opt-in, for read-heavy data, with a freshness budget
- EVT-15 · Consumers: write in the transaction, show after commit
- MOD-08 · A module has no lifecycle of its own
- MOD-09 · A module asks the platform itself for what it needs

## CRIT-01 · Create a module only for a bounded context of its own

- **Rule:** a new module needs all three: (1) its own language and rules, (2) data only it writes, (3) it can change or fail without dragging
  others. If it shares a transactional invariant with an existing aggregate, it is a feature of that module.
- **Why:** a wrong cut means distributed transactions or a module that is only a folder.
- **Good:** Notifications: own outcome tables, Identity keeps working when mail fails. **Bad:** a "Profiles" module that must update
  `Principal` in the same commit.

## CRIT-02 · Extract to platform on the second real use, without business rules

- **Rule:** code moves to `src/Platform` only when a second module really needs it now and it holds no business rules (ARCH-18).
- **Why:** a premature shared library couples modules to guesses.
- **Bad:** moving a module's helpers to platform "because Payroll might need them".

## CRIT-03 · Add a dependency only when it passes the dependency checklist

- **Rule:** a new package needs, each justified in one line: (1) the BCL or a present dependency cannot do it; (2) maintained; (3) license MIT,
  Apache-2.0 or BSD; (4) wide adoption; (5) if infrastructure, it sits behind a port (DES-03).
- **Why:** each dependency is attack surface, upgrade work and lock-in.

## CRIT-04 · The request does only what the client waits for

- **Rule:** an HTTP request does only what its answer needs. Slow work, third-party calls the client does not wait for and retryable work run
  out of the request, triggered by an event or a job; when the client must follow it, answer `202 Accepted` with `Location` (HTTP-28). Never a
  fire-and-forget task in the Api for work that must happen.
- **Why:** a crash or deploy loses in-memory work; slow calls eat the latency budget.

## CRIT-06 · Ask with a query port, react with an event

- **Rule:** when a module needs an answer to continue its own work now, it calls the owner's read-only `I<Module>Queries` port in
  Contracts, which takes a batch of ids (checked by a test, so cross-module reads cannot become N+1). When it must act
  because another module's state changed, it consumes that module's integration event; the owner never calls the reactor to make it act. Query
  ports are the default; keep a local copy (projection) of another module's data only with a named reason (reporting across modules, survive
  the owner's outage, such as the kitchen during service, or an SQL join) and its consistency window. A price or name captured when an order is
  placed is domain data of the order, not a projection.
- **Why:** the owner stays unaware of who reacts; each copy is a second source of truth.
- **Good:** Identity raises `OwnerCodeIssued`; Notifications mails it. **Bad:** Identity calling a Notifications service after registering.
- **Projections:** build one only when a query needs it; own data is projected in the same transaction, other modules' data from their
  events (CQRS-11, EVT-24).
- **Aliases:** CRIT-05, ARCH-06, EVT-06, EVT-23, CQRS-11, EVT-24.

## EVT-22 · Payload = the fact + the state that changed

- **Rule:** an event carries the fact, the ids, and the changed data a reasonable consumer needs to react without calling back; never the whole
  aggregate nor sensitive data no consumer needs.
- **Why:** consumers stay decoupled from the producer's model; less PII travels.
- **Bad:** an `OwnerChanged` with the whole owner, password hash included.

## UOW-08 · Nothing external inside the transaction

- **Rule:** effects that must happen once a command commits (mails, third-party calls, other modules) leave after the commit through a durable
  mechanism (today: the outbox). Nothing external runs while the transaction is open.
- **Why:** an external call cannot roll back; inside the transaction it holds locks for a network round trip.
- **Bad:** calling the mail provider from a command handler.
- **Aliases:** EVT-27, PERF-03.

## CACHE-02 · Cache only by opt-in, for read-heavy data, with a freshness budget

- **Rule:** cache only data that is read far more than it changes, as an opt-in decorator of a query handler or a cross-module query port, with a
  stated freshness budget. Never cache security state or data the user just wrote. An integration event evicts the entries it affects. Ephemeral
  state (counters, locks, windows) is not cache: it lives behind its own port.
- **Why:** a cache is a second copy that can be stale; stale security state or a user not seeing their own write are bugs, not trade-offs.
- **Aliases:** CACHE-03, CACHE-05, CACHE-09, CRIT-07, CRIT-08, SEC-17.

## EVT-15 · Consumers: write in the transaction, show after commit

- **Rule:** a consumer writes its effect in the same transaction as its inbox claim; anything visible outside (mail, another call) happens after
  the commit, and a slow external call happens before the claim. After-commit handlers are only for effects that may be lost. A creation the
  client may retry accepts an `Idempotency-Key`.
- **Why:** a retried message or request must not do the effect twice, and a lost one must not leave half of it.
- **Aliases:** UOW-09, CQRS-10, HTTP-26.

## MOD-08 · A module has no lifecycle of its own

- **Rule:** work a module must do when the host starts or stops is a standard `IHostedService` it registers in `Add<M>`; options it
  needs are bound with `ValidateOnStart`. No module start, stop or init hook.
- **Why:** the host already runs hosted services in order and fails at start on invalid options; a second lifecycle is one more
  thing to order and to forget.
- **Bad:** an `IModule.InitializeAsync` the host calls after `Build()`.

## MOD-09 · A module asks the platform itself for what it needs

- **Rule:** `Add<M>` calls every platform `Add…` it needs itself instead of relying on the host or another module to have called it;
  every platform `Add…` is idempotent, so calling it twice is harmless. `Add<M>` itself runs once because the host lists it once.
- **Why:** a module that works only when the host remembered a call breaks when it is moved to another host or listed alone in a test.
- **Bad:** a module that resolves `TimeProvider` and assumes the host called the platform's registration first.
