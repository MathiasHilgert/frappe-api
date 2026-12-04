# Design

Judgment rules for any task that creates or changes a type. Layering itself (which project may reference which) is checked by
`LayeringTests`. Here is only what a tool cannot see.

- DES-02 · Give every type one responsibility
- DES-03 · Put every dependency outside the module's code behind a port
- DES-06 · Apply a pattern only for its symptom, and say so
- DES-08 · Answer the coupling checklist for every new type
- DES-09 · No abstraction without a second implementation or a test need
- DES-10 · Prefer composition over inheritance

## DES-02 · Give every type one responsibility

- **Rule:** a type has one reason to change, stated in its XML summary; when the summary needs "and", split it. Handlers orchestrate; rules live
  in aggregates, value objects or policy objects.
- **Why:** a change touches one type; tests target one behavior.
- **Good:** `CloseTableHandler` finds the table through `ITables`, calls `table.Close(now)`, returns. **Bad:** a handler that
  validates seats, computes the bill and sends the receipt itself.

## DES-03 · Put every dependency outside the module's code behind a port

- **Rule:** the database, mail, maps, payment, storage, third-party HTTP, the broker and the clock are reached only through a port owned
  by the module (or a platform abstraction such as `TimeProvider`). For the database the ports are the repositories: one per aggregate root
  for writes, `I<Area>Queries` for reads, and the unit of work to commit. Vendor and EF types never appear in a port's signature.
- **Why:** use cases read as the business and are unit-tested without infrastructure; the implementation behind a port can change without
  touching them.
- **Good:** `IOrderRepository.FindAsync(id)`, `IMailer` with a vendor adapter and a logging adapter. **Bad:** a handler that takes `OrdersDb` or
  calls `HttpClient` against a vendor URL.

## DES-06 · Apply a pattern only for its symptom, and say so

- **Rule:** propose a pattern when the code shows its symptom. Name the symptom, the change it makes cheap and its cost in the plan or finding.
  When unsure which pattern fits, search and cite the source (absorbs DES-07).
- **Why:** patterns pay only against a real change; ceremony without a symptom is cost.
- **Good:** "a `switch` on the notification kind grows per kind → one class per kind". **Bad:** "added a factory for flexibility".

| Symptom in the code | Pattern | In this repo / in .NET |
|---|---|---|
| We may switch vendor (mail, maps, payments, storage); a vendor SDK leaks into use cases | **Port + Adapter** (hexagonal) | `IMailer` with a vendor adapter and a logging adapter; `IAddressProvider` (Google). Application owns the port, Infrastructure the adapters |
| The adapter is chosen by configuration or environment | **Factory / selection at composition** | `MailerSelection`; keyed services (`AddKeyedScoped`, `[FromKeyedServices]`) |
| A `switch`/`if` chain on a type, kind, region or plan picks behavior, and grows with each case | **Strategy** (one class per case behind an interface, resolved by key) | Notification kinds under `src/Modules/Notifications/Extensions/Frappe.Notifications.Messages.*`; keyed services or `IEnumerable<IStrategy>` with a `Supports(...)` |
| A closed, known set of variants with data | **Closed hierarchy / union + exhaustive switch** | `public closed record Error` (see `csharp`) |
| The same cross-cutting step around many operations | **Decorator / pipeline** | `InstrumentedQueryHandler`, `TransactionalCommandHandler`, `CachedEffectiveCalendars`; Polly pipelines |
| Another module's or vendor's model would leak into ours | **Anti-corruption layer / Translator** | `IIntegrationEventTranslator`; a Contracts query port with its own records (ARCH-06) |
| Business rules combine (eligibility, pricing, permissions) and are tested one by one | **Specification / Policy** objects | Small classes with `IsSatisfiedBy`, composed; or a policy port the use case asks |
| An entity's allowed actions depend on its state | **State machine in the aggregate** (guarded transitions, `Result` on invalid ones) | `Principal.ActivateOwner/SuspendOwner` returning `RuleViolation` |
| A computation runs in steps that vary independently | **Pipeline of steps** (or template method) | Prefer a list of steps over inheritance (DES-10) |
| A fact must reach other modules reliably | **Domain event → Outbox → Integration event** | `OutboxInterceptor`, relay, inbox consumers |
| A module needs another's data on a hot path or during its outage | **Local projection / read model** fed by events | Only under CRIT-05 |
| Creating a valid object needs rules | **Value object with a factory** returning `Result` | `Email.Create`, `OwnerName.Create` |
| Expensive or remote reads repeated | **Cache-aside** with event eviction | a cached query handler or a cached cross-module query port (CRIT-07) |
| Retries, timeouts, circuit breaking to a remote | **Resilience pipeline** (`Microsoft.Extensions.Resilience`) | Resend mailer pipeline |

## DES-08 · Answer the coupling checklist for every new type

- **Rule:** before adding a type, answer each question; a "yes" needs a fix or a stated reason:
  1. Does it depend on a concrete class where a port would let us replace or test it?
  2. Would changing a vendor, a channel or a storage touch more than one adapter?
  3. Does it know another module's tables, internals or vendor types?
  4. Would adding the next case mean editing a growing conditional instead of adding a class?
  5. Could another module not reuse it without dragging in this module's internals?
- **Why:** coupling is cheapest to remove before the type has callers.

## DES-09 · No abstraction without a second implementation or a test need

- **Rule:** an internal type with one implementation and no test that needs a fake gets no interface. Ports (DES-03: repositories included)
  and cross-module query ports in Contracts always have one.
- **Why:** each interface is a jump a reader pays for.
- **Good:** `IMailer` (vendor port, replaced in tests). **Bad:** `IOrderViewMapper` with one implementation used by one handler.

## DES-10 · Prefer composition over inheritance

- **Rule:** share behavior by composing small types (decorators, steps, strategies); inherit only from platform bases meant for it
  (`AggregateRoot`, closed hierarchies). Cross-cutting behavior is a decorator or pipeline step (absorbs DES-05).
- **Why:** a base class couples every subclass to its changes.
- **Good:** `RetryingMailer(IMailer inner, ResiliencePipeline pipeline) : IMailer`. **Bad:** `RetryingMailer : SmtpMailer`.
