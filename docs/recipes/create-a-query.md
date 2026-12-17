# Create a query

```sh
just new query Orders GetOrder --aggregate Order     # one, by its id
just new query Orders ListOrders --aggregate Order   # a page, with a cursor
```

Each comes with its own query service, its response, the endpoint and the tests.

## Then

1. Choose what the response shows. Change the record, the projection in the query service and the tests together.
2. For a list, add its filters as `ListWidgets` does in `tests/Reference/Widgets`, and the index they need.
3. Run the tests, then `just accept-snapshots`, then `just check`.

## Rules

- A query reads through its query service. It never loads an aggregate and never changes anything.
- The response is plain values. `Version` is what the caller sends back as `If-Match`.
- Both queries ask for the same permission, `orders.order.view`. Split it only when some people may see less.
