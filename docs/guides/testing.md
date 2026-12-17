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

## Snapshots

Permissions, subjects, message schemas, metrics, alert rules and the OpenAPI document are compared with committed files. When a
test says one changed:

1. Read the difference. It is what clients and other modules will see.
2. Run `just accept-snapshots`.
3. Commit the changed `*.verified.*` file with the code.
