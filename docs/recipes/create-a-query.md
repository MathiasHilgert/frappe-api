# Create a query

```sh
just new query Orders GetOrder --aggregate Order     # one, by its id
just new query Orders ListOrders --aggregate Order   # a page, with a cursor
just new query Orders ListOrders --aggregate Order --paging offset   # a numbered page, with the total
```

Each comes with its own query service, its response, the endpoint and the tests.

## Which page

| | Cursor, the default | Offset |
| --- | --- | --- |
| Use it when | The list grows without end, or is scrolled | A person jumps between pages or needs the total, and the list stays small |
| The client sends | `limit`, `cursor`, `sort` | `page`, `pageSize`, `sort` |
| It answers | `items`, `nextCursor` | `items`, `page`, `pageSize`, `total` |
| Order | Creation, which is what is generated. `ListBusinesses` is one by name | Any field the endpoint allows |
| While rows are added or removed | A row already there is never repeated or skipped | It can be |
| Cost of a far page | The same as the first | Every row before it is read |
| Copy | `ListWidgets` | `ListWidgetsInventory` |

Both hold 25 items by default and 100 at most. A list whose ids are not UUIDs uses offset.

## Then

1. Choose what the response shows. Change the record, the projection in the query service and the tests together.
2. For a list, add its filters as the example in `tests/Reference/Widgets` does, and the index they need.
3. Run the tests, then `just accept-snapshots`, then `just check`.

## Rules

- A query reads through its query service. It never loads an aggregate and never changes anything.
- What it reads is of one moment, however many statements it takes. A list with several lists in it takes one more for each, with
  `AsSplitQuery`: joined, they would multiply each other.
- A numbered list filters in one place, for its page and its total, and breaks ties by id.
- The response is plain values. `Version` is what the caller sends back as `If-Match`.
- A response that also says something its version does not tell is `IRevised`: its `ETag` changes with that too.
- What nobody should look at without leaving a trace is `[Audited]`: who asked is in the audit before the answer leaves, and
  when it cannot be written the answer is a 503. The handler itself, and no class it calls, says what it showed with `IAuditNote.About`, and does not
  build without it. Copy `GetPhoto`, in `tests/Reference/Widgets`.
- What only some may see of the same answer asks for one permission more: `[AlsoAsks("orders.order.view_costs")]` on the
  message, so that it can be granted, and `ICallerPermissions` in the handler. Who asks by name for what they may not see is
  answered with `Error.Forbidden`. Copy `ListAuditEntries`, in `src/Modules/Audit`.
- Both queries ask for the same permission, `orders.order.view`. Split it only when some people may see less.
