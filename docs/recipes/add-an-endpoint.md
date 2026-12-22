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

- A command that runs over HTTP needs a `[Permission]`, or is `[Public]` on a route of no business. A `[System]` one is
  refused.
- What creates requires an `Idempotency-Key`; what changes one aggregate takes an `If-Match`.
- The request reports every invalid field at once, through `RequestValidator`.
- The endpoint holds no rule and opens no transaction.

## A route of no business

Every route of a business lives below it: `/v1/businesses/{businessId}/orders`. A catalogue everyone reads the same, such
as countries, lives at `/v1/countries`: its endpoint implements `IGlobalEndpoint` instead of `IEndpoint`, and nothing
else changes.

- Its use case is `[Public]`: a permission is granted inside a business. Anything else stops the start.
- It runs in no tenant, so it reads only global tables: every other table answers no rows.
- Its route starts with its resource, never with `businesses`, and carries no module: two modules with the same resource stop the start.
- It is answered in the language of the request, and takes no `Idempotency-Key`.
- What it caches goes under `CacheKeys.Global` or `CacheKeys.GlobalLocalized`: every business is served the same value.
  What comes from a private table is never cached. Only work in no tenant keeps such a value. The work of a business is served it when it is there, creates its own
  and keeps nothing when it is not, and drops it after changing what it copies.

Copy `ListMaterials`, in `tests/Reference/Widgets`.
