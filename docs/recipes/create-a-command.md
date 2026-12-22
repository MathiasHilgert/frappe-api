# Create a command

```sh
just new command Orders PlaceOrder --aggregate Order
```

The first command of an aggregate creates the aggregate: typed id, name, errors, repository, table, builder, fake and
the test that no other tenant sees it. Every later command adds a method to the aggregate that exists:

```sh
just new command Orders ServeOrder --aggregate Order
```

Both come with the handler, the domain event, the permission, the endpoint and the tests.

| Option | When |
| --- | --- |
| `--event OrderFed` | The past tense the tool guesses is wrong |
| `--system` | Only a subscriber, a job or a saga runs it: no permission and no endpoint |

## Then

1. Write the test of the rule in the unit tests, and watch it fail.
2. Write the rule in the aggregate. What cannot be done returns an `Error` from `OrderErrors`; it never throws.
3. Replace the generated column if it is not the state you need. It is there so the change has something to show.
4. [Add the migration](change-the-schema.md).
5. Run the tests, then `just accept-snapshots` for the new permission, then `just check`.

## When it needs more than the generated data

Change the command and the method first. Then delete its endpoint, its request and the tests of both, and generate them
again from the command as it is now: [add an endpoint](add-an-endpoint.md).

## Rules

- One command changes one aggregate. A second one changes through an event.
- A command carries value objects, typed ids, enums, booleans and dates. Any other value gets a value object with a
  `Create` that validates it.
- The handler never saves and never opens a transaction.
- Time comes from `TimeProvider`.
- What is counted outside the database, or committed before the last step, goes through `IOncePerRun`: when the connection
  is lost, the platform runs the handler again. It remembers within one run of one process. A message that is delivered
  again is another run, so a call to a provider still needs its key.
- What may be done a while later is refused with `Error.TooSoon` and how long to wait: the caller gets a 429 with
  `Retry-After`.

A critical command also declares its objective: `[Slo(...)]`, as `AssembleWidget` does in `tests/Reference/Widgets`.
