# Testing

Write the test of the rule first, against the aggregate. Then one test per boundary it crosses.

| Question | Kind | With |
| --- | --- | --- |
| Does the rule hold? | Unit, on the aggregate or the handler | The module's builders and fakes, `FakeTimeProvider` |
| Does the request become the command? | Unit, on the request record | Nothing |
| Does a saga take the right step? | Unit | `SagaHarness<TSaga, TState>` |
| Does it work over HTTP, with its permission? | Integration | `app.HttpFor(tenant, permissions)` |
| Does no other tenant see it? | Integration, one per aggregate | `app.ScalarAsRuntimeAsync` |
| Is a repeated message handled once? | Integration | `app.Broker.PublishAsync` |
| Does a job reach every tenant? | Integration | The module's `JobsApp` |
| Does a route ask the database no more than it needs, and by an index? | Integration | `StatementRecorder`, `app.ReadsOfAsync` |

Integration tests run on real PostgreSQL and NATS in containers: Docker must be running.

## Run them

```sh
just test                # everything
just test unit           # or architecture, or integration
dotnet test --project tests/Modules/Orders/Frappe.Orders.UnitTests
```

## Rules

- A test makes its own tenant with `app.NewTenantAsync()`, so tests run at once and nothing is cleaned up.
- Wait with `FrappeApp.WaitUntilAsync`. Never sleep.
- Never retry a flaky test: [quarantine it](pull-requests.md#a-flaky-test) with an issue.
- Fakes are written by hand. There is no mocking library, no in-memory database and no SQLite.

## What a route costs

`StatementRecorder` holds what the modules ask the database while it lives. A test that says the number notices the
query inside a loop that nobody saw in the review:

```csharp
using var recorder = new StatementRecorder();
using var response = await client.GetAsync(new Uri($"widgets/{id.Value}", UriKind.Relative));

await Assert.That(recorder.Statements).Count().IsEqualTo(1);

var reads = await app.ReadsOfAsync(tenant, recorder.Statements.Single());
await Assert.That(reads.Where(read => read.IsWhole)).IsEmpty();
```

- Arrange before the recorder exists, or call `Clear()`.
- One save is one statement, whatever rows it writes. The session, the tenant, the idempotency, the audit and the outbox
  are of the platform, and are not counted.
- `IsWhole` says that PostgreSQL reads the whole table because no index helps. It knows nothing of the time a query
  takes.
- Every fixture refuses a statement that names the schema of another module, in whatever test sends it.

## Snapshots

Permissions, subjects, message schemas, metrics, alert rules and the OpenAPI document are compared with committed files. When a
test says one changed:

1. Read the difference. It is what clients and other modules will see.
2. Run `just accept-snapshots`.
3. Commit the changed `*.verified.*` file with the code.
