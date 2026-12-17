# Add an endpoint

`just new command` and `just new query` already create one. Use this for a use case that has none, or to make it again
after its parameters changed:

```sh
just new endpoint Orders ServeOrder
```

It reads the command as it is now and creates the endpoint, the request record and the tests. It overwrites nothing, so
delete the old ones first.

## Then

1. Check the route. It is permanent once a client uses it.
2. Run the tests, then `just accept-snapshots`, then `just check`.

## Rules

- A command that runs over HTTP needs a `[Permission]`. A `[System]` one is refused.
- What creates requires an `Idempotency-Key`; what changes one aggregate takes an `If-Match`.
- The request reports every invalid field at once, through `RequestValidator`.
- The endpoint holds no rule and opens no transaction.
