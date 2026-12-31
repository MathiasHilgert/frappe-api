# Create a command

```sh
just new command Orders PlaceOrder --aggregate Order
```

The first command of an aggregate creates the aggregate: typed id, name, errors, repository, table, builder, fake and
the test that no other tenant sees it. Every later command adds a method to the aggregate that exists:

```sh
just new command Orders ServeOrder --aggregate Order --noun Service
```

Both come with the handler, the domain event, the permission, the endpoint and the tests.

| Option | When |
| --- | --- |
| `--noun Service` | It changes what exists over HTTP: its route ends with [the noun of what happens](add-an-endpoint.md#names-of-a-route) |
| `--event OrderFed` | The past tense the tool guesses is wrong |
| `--system` | Only a subscriber, a job or a saga runs it: no permission and no endpoint |

## Then

1. Write the test of the rule in the unit tests, and watch it fail.
2. Write the rule in the aggregate. What cannot be done returns an `Error` from `OrderErrors`; it never throws.
   Give each new error [its title](write-a-text.md#the-title-of-an-error), in every language.
3. Replace the generated column if it is not the state you need. It is there so the change has something to show.
4. [Add the migration](change-the-schema.md).
5. Run the tests, then `just accept-snapshots` for the new permission, then `just check`.

## When it needs more than the generated data

Change the command and the method first. Then delete its endpoint, its request and the tests of both, and generate them
again from the command as it is now: [add an endpoint](add-an-endpoint.md).

## Rules

- One command changes one aggregate. A second one changes through an event. Two of one module may change together when they would
  contradict each other in between, as a branch that moves and its hours: hold both rows, always in the same order, and say with
  `[VersionOf<Branch>]` which one the `If-Match` is of.
- A command carries value objects, typed ids, enums, booleans and dates. Any other value gets a value object with a
  `Create` that validates it.
- The handler never saves and never opens a transaction. When a row has to give something unique up before another takes it, as a
  branch that ended and one that takes its name, the first part goes through `IWriteFirst`: it is written before the rest, and
  committed with it.
- Time comes from `TimeProvider`.
- What it changes is audited by itself, under its name: `orders.place_order`. Before renaming the class, keep the old name
  with `[Audited(Name = "place_order")]`: the history is searched by it, and `actions.verified.txt` shows the change.
- A person reads its text and not its name. `just new` writes the English one in `<Module>AuditTexts.resx` and leaves the
  Spanish one marked: write it, in the infinitive, since it also names what was refused.
- The errors of a new aggregate have their titles in `<Module>ErrorTexts.resx` in the same way: write the Spanish ones.
- Why it is done, when somebody writes it, goes to `IAuditNote.Because`.
- A command somebody comes in, goes out or proves who they are with is `[Audited(Kind = AuditKind.Session)]`: its failures are
  recorded too. `IAuditNote.About` names the account they tried, and `IAuditNote.ProvedToBe` who it was once they proved it.
  Copy `SignInWithPassword`, in the module Identity. One that also changes something, as a password that is recovered, stays a
  change and calls `IAuditNote.TriesToComeIn` when the try begins: only its failures are of a session.
- Whoever is refused leaves an entry with no work of yours.
- Many rows at once are changed with `DeleteAuditedAsync` and `UpdateAuditedAsync`. `ExecuteDelete`, `ExecuteUpdate` and SQL that
  writes skip the audit, and do not compile without a reason. A command of Npgsql does compile: a table written that way is
  `[NotAudited]`, and says why.
- What is counted outside the database, or committed before the last step, goes through `IOncePerRun`: when the connection
  is lost, the platform runs the handler again. It remembers within one run of one process. A message that is delivered
  again is another run, so a call to a provider still needs its key.
- A statement takes 25 seconds at most (`Persistence:StatementTimeout`), all that it waits for somebody else included, and
  what is sent at once, as a save of several rows, 30. Past that the unit of work is undone and not run again, and the
  caller gets a 503 with `Retry-After`. There is nothing to write for it.
- What may be done a while later is refused with `Error.TooSoon` and how long to wait: the caller gets a 429 with
  `Retry-After`.

A critical command also declares its objective: `[Slo(...)]`, as `AssembleWidget` does in `tests/Reference/Widgets`.
