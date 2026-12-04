---
name: frappe-conventions
description: "Trigger: write, review or plan code in frappe-api; a rule id like DATA-04. The judgment rules no tool can check; every other rule is a build or test failure that names its id."
license: Apache-2.0
metadata:
  author: "MathiasHilgert"
  version: "5.0"
---

## Activation Contract

Use before writing, reviewing or designing anything in this repo. Read the rows of **By task** or **By path** that match; each rule file is
short. To look up a rule id you saw in code or in a failure, search the repo for the id: it is written where the rule is checked.

## Module shape (checked by the build and the architecture tests)

Each module is five projects under `src/Modules/<M>/`:

| Project | Holds | May reference |
|---|---|---|
| `Frappe.<M>.Domain` | aggregates, value objects, `I<Root>Repository` beside its root, `Events/` (domain events) | the kernel only |
| `Frappe.<M>.Application` | one folder per use case (message + handler), `Abstractions/` (ports, `I<M>UnitOfWork`), `I<Area>Queries` and read models, `IntegrationEventHandlers/`, `<M>Metrics` | its Domain, any module's Contracts |
| `Frappe.<M>.Infrastructure` | `Persistence/` (DbContext, configurations, repositories, queries, migrations), one folder per provider, `<M>Module.cs` | its Application and Domain |
| `Frappe.<M>.Api` | HTTP endpoints, their request and response records | its Application and Contracts, never Infrastructure |
| `Frappe.<M>.Contracts` | `IntegrationEvents/`, the public API other modules may call | `Frappe.IntegrationEvents` only (ARCH-20) |

EF Core and Npgsql are referenced only by Infrastructure. Tests: `Frappe.<M>.UnitTests` (`Domain/`, `Application/`, `Fakes/`,
`ContractSuites/`; no database) and `Frappe.<M>.IntegrationTests` (Postgres in Testcontainers; runs the same contract suites on the EF
implementations).

What a host sees of a module is at most two extension methods: `<M>Module.Add<M>(this IHostApplicationBuilder)`, which registers
the module's services, and, only when the module serves routes, `Map<M>(this IEndpointRouteBuilder)` in the `.Api` project, which
maps its endpoints. `<M>Module` and its `Add<M>` live in `Frappe.<M>.Infrastructure` (MOD-01), never in `.Api` or a project
without a suffix, and only `.Api` references ASP.NET Core (MOD-04). The host calls them from its one list of modules. There is no
module type or interface, and nothing scans assemblies for modules. A module has no lifecycle of its own: start and stop work is a
standard `IHostedService` registered in `Add<M>`, and options use `ValidateOnStart` (MOD-08).

## One way to write everything

A message is a `record`; a handler is a class with one `Handle(message, cancellationToken)` that implements one platform interface.
A generator writes `Add<M>Handlers` for the module's Application assembly, and `Add<M>` calls it directly (CQRS-12). The handler is
`internal sealed`, named `<Message>Handler`, and implements one port for a `record` message (CQRS-02); a message has exactly one handler
(CQRS-03). A query never answers a collection: never an array or an `IEnumerable<T>` (CQRS-09). Messages and handlers are `internal`,
visible (`InternalsVisibleTo`) only to the module's own Api, Infrastructure and tests.
A caller takes the port (`ICommandHandler<,>`, `IQueryHandler<,>`) and never the handler class (CQRS-13), then calls
`Handle(message, cancellationToken)`. An endpoint calls a handler; a command handler may call a query handler and never a command
handler; a hosted service resolves the port from a scope it creates.
`if (x is Failure failure) return failure;` is the one failure check, on `Result` and on `Result<T>` alike; after it the value is read
with `x.Value`, which throws on a failed result (no `IsSuccess`, no `UnreachableException`).
The build checks CQRS-02, CQRS-03, CQRS-09, CQRS-12 and CQRS-13.

| To... | Write | Implement or call |
|---|---|---|
| add a use case | `record CloseOrderCommand(...) : ICommand` | `ICommandHandler<CloseOrderCommand>` |
| add a query | `record GetOrdersQuery(...) : IQuery<T>` | `IQueryHandler<GetOrdersQuery, T>` over `I<Area>Queries` |
| raise a domain event | `record OrderClosedDomainEvent(...) : IDomainEvent` in Domain | `Raise(...)` inside the aggregate |
| react inside the module (same transaction) | — | `IDomainEventHandler<OrderClosedDomainEvent>` |
| tell other modules | `record OrderClosedIntegrationEvent(...) : IIntegrationEvent` in Contracts | `IIntegrationEventOutbox.EnqueueAsync` |
| react to another module (after its commit, at least once) | — | `IIntegrationEventHandler<PaymentCapturedIntegrationEvent>` with `[Subscription("name")]` |
| record a business metric | a `[Counter<T>]` partial in `<M>Metrics` | call it from an integration event handler |
| receive an HTTP body | `record PlaceOrderRequest(...)` in Api, never the command or query (API-12) | `request.ToCommand()` in the endpoint |
| answer with an HTTP body | `record OrderResponse(...)` in Api, never the read model (API-13) | `result.ToHttpResult(OrderResponse.From)` |
| answer a creation | the same response record | `result.ToCreated(id => $"/orders/{id}", PlacedOrderResponse.From)` (201 with `Location`) |
| map an endpoint | `routes.MapGroup(string.Empty).RequireAuthorization()`, or `.AllowAnonymous()` on purpose (SEC-18) | one `Map<Area>` per `*Endpoints` class |
| test an endpoint | one request per endpoint in IntegrationTests (TEST-26) | `app.SendAsync("POST /orders/{orderId:guid}/close", ...)` (`Frappe.Testing.Http`) |
| send an enum outside the code | `value.ToCode()` (`EnumCode`); in a column, `StoredText.Converter<T>()` with `StoredText.Check<T>("column")` | the same snake_case code in a column, an event and a metric tag |

A command handler finds its root through its repository (one per handler, CQRS-15), calls its behavior and ends with
`unitOfWork.CommitAsync`, which dispatches the domain events, writes the outbox and commits in one transaction. What must change in a
second aggregate is a handler of the domain event the first one raised. Commands and queries are named `<Message>Handler`;
event handlers `<Purpose>On<Event>`. Counts, durations and failures per message are recorded by the platform with no module code.
`unitOfWork.CommitAsync`, domain events and paging arrive with persistence; the sample module does not show them yet.
An endpoint hands the message to the port and answers with `result.ToHttpResult(...)` or `result.ToCreated(...)`.
Mappings are written by hand on the type the caller holds: `request.ToCommand()` on the request, `OrderResponse.From(model)` on the
response; no mapping library and no mediator (ARCH-21). A request or response record holds plain values and records of its own
project (API-14); an integration event holds plain data only (EVT-33).
The subscription name is the inbox key: it stays when the class is renamed. A host calls `AddOutboxDispatch` once to deliver the outbox.
Integration events arrive at least once and in no guaranteed order: a handler that needs order checks the state it reads. A version
of an event that no handler subscribes to, or a name no registered module declares (a renamed event), fails its delivery instead of
being dropped: publish a new version only with its handlers and never change the name in `[IntegrationEvent]`. A host that calls
`AddOutboxDispatch` registers every module.
A message that failed five times is set aside and logged; once the handler is fixed, an operator puts it back by
hand with the host's own executable (`dotnet Frappe.Api.dll outbox requeue`), which the host's `Program.cs` hands to
`OutboxCommand.RunAsync` before it starts.
Processed messages and their inbox rows are deleted after `OutboxDispatchOptions.Retention` (seven days).

## How the rules are split

| Kind | What | Where it is guaranteed |
|---|---|---|
| Contracts (strict) | HTTP API, error codes, integration events, module boundaries | committed contracts + contract tests, oasdiff, Spectral, architecture tests |
| Code hygiene | formatting, naming, sealing, banned APIs, layout, data model, migrations | the build (warnings are errors), `dotnet format`, squawk, architecture tests |
| Judgment | decisions no tool can see | review, with the cards in this skill |

Nothing is deferred: a rule is either a build or test failure that names its id, or a card here.

The golden rule: **if a tool can check it, it is not written here as prose; the tool's message is the documentation.** A rule that no tool checks
and no reviewer will check is a wish, not a rule.

## Hard Rules

1. Load on demand: match your task in **By task** and your changed paths in **By path**.
2. Cite rules by id (`DES-03`) in plans, findings and commits. A finding without a rule id is an opinion; say so.
3. Trust the tools: if the build, a test or a linter passes, do not re-review what it checks. If a judgment rule could be checked by a tool,
   say so in a convention proposal.
4. Exceptions live only in the code, next to the exception: `// Exception to DES-09: <reason>` or an analyzer suppression whose `Justification`
   starts with the id.
5. Right to object: if a rule is wrong or missing a case, keep following it and return a **convention proposal**. No agent edits a rule file on
   its own.
6. A judgment card that a tool could check is a `tool` proposal; a missing rule is a `missing` proposal.
7. Rule ids are permanent. A merged rule keeps its old ids as **Aliases**; an id never changes meaning.

## Convention proposal (writers and critics return it; the user decides)

```json
{ "rule": "DES-09", "kind": "change | exception | inconsistency | missing | tool",
  "evidence": "path:line and why the rule fails here",
  "proposal": "the new rule text, the exception wording, or the tool that would check it" }
```

## By task

| If you will… | Read |
|---|---|
| create or change any type | design, craft, csharp |
| start a feature, decide where it lives, add a module or a package | boundaries |
| add a use case, model an aggregate, value object or error | domain, design |
| read another module's data, publish or consume an event | boundaries, contracts |
| add or change a table | data |
| add or change an HTTP route, request, response, error code | http |
| write or change tests | tests |
| add or change a workflow, an action, a CI script or the lint configuration | ci |
| look up a rule id you saw in code | search the repo for the id |

## By path (reviewers: union of every matching row)

| Diff touches | Read |
|---|---|
| `src/Modules/*/*.Domain/**` | domain, design |
| `src/Modules/*/*.Application/**` | domain, design |
| `src/Modules/*/*.Infrastructure/**`, `**/Migrations/**` | data |
| `src/Modules/*/*.Api/**`, `contracts/openapi/**` | http |
| `src/Platform/**` | design, boundaries |
| `src/Modules/*/*.Contracts/**`, `contracts/events/**` | contracts, boundaries |
| `tests/**` | tests |
| `.github/**`, `eng/**`, `.justfile` | ci |
| any `*.cs` | craft, csharp |

## Card format

```markdown
### DES-09 · No abstraction without a second implementation or a test need

- **Rule:** one or two imperative sentences.
- **Why:** the consequence it prevents.
- **Good:** / **Bad:** a short snippet, when it helps.
- **Aliases:** older ids merged into this one, if any.
```

Judgment cards carry no **Enforced by** line: by definition review enforces them. Tool-checked rules have no card; their check's failure
message names the id and states the rule.
