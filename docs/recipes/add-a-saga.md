# Add a saga

Use one when a process waits: for another module, for a third party or for a person. If it fits in one transaction it is
a command; if it only reacts once, it is [a subscriber](react-to-an-event.md).

```sh
just new saga Orders AwaitPayment --on OrderPlaced --until OrderPaidV1
```

| Option | Is |
| --- | --- |
| `--on` | The domain event that starts it |
| `--until` | The integration event that ends it. It must carry the id of the aggregate: `OrderId` |

That creates the state and its table, the private messages that start it and time it out, and tests of every step.

## Then

1. Choose the deadline.
2. Decide what a timeout does. It usually asks for a cancellation and waits for the answer; it does not assume one.
3. Call the module's own handlers from the steps, and send commands to other modules with `context.Send`.
4. [Add the migration](change-the-schema.md), then run `just check`.

## Rules

- Every wait has a timeout. The build fails without one.
- A command that is sent expires before the timeout that waits for it.
- A timeout that nobody could handle, as when the database was down, is sent again for a day, less and less often. After
  that it waits in the dead letters for a person.
- A late answer can arrive after the end. A finished saga drops it; say what happens when that is not enough.
- Rules stay in the aggregates. A saga only decides what comes next.

The full example, with a cancellation and a reversal, is `CalibrateWidgetSaga` in `tests/Reference/Widgets`.
