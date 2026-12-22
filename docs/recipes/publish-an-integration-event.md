# Publish an integration event

The aggregate already raises the domain event. Publish it:

```sh
just new event Orders OrderPlaced
```

That creates `OrderPlacedV1` in Contracts, the publisher that maps one to the other and its test. It is published after
the commit, at least once.

## Then

1. Add what its readers need as plain values, to the record and to the publisher.
2. Run the tests, review the new schema, and run `just accept-snapshots`.
3. Run `just check`.

## Rules

- It says what happened, in the past tense. It is never a request.
- It carries ids and plain values: no value object and no personal data. Readers ask the facade for the rest.
- Once released, a version changes only by adding an optional property. Anything else is `OrderPlacedV2`, published
  beside the first until nobody reads it.
- Its envelope says who started the work, by kind and id and never by name, also in a global event. It is there to be
  written down: a subscriber decides nothing with it.
- The name in `[Event("...")]` is permanent, whatever happens to the class.

## An event of no business

A change to data that belongs to no tenant, such as a new holiday, has no business to travel in. Say so in the contract:

```csharp
[Event("widgets.material.repriced", IsGlobal = true)]
public sealed record MaterialRepricedV1(string Material, decimal PerKilo) : IIntegrationEvent;
```

- An aggregate of no tenant publishes one, never a tenant's. A private one says what happened to an id, and nothing of what
  it holds: `AccountRegisteredV1`, in Identity. Its domain event carries value objects, never their text: the compiler
  refuses a publisher that reads a personal type, and cannot tell a text that was one.
- A global event never names a tenant or a language, even when a business caused it. Any other message with no tenant is refused,
  as before.
- Becoming global, or stopping, is a breaking change: it is a new version.
- A message private to the module says it the same way, `[InternalMessage("...", IsGlobal = true)]`, and a private aggregate
  may send that one: a mail to somebody with no business. Work of a tenant never sends one with `IMessageSender`;
  one that a private aggregate publishes leaves whoever changed it. It carries no language either: the module keeps
  the one of the person, and its composer reads it. Copy `BackupNamedNotification`.
- Its subscriber runs in no tenant, so it reaches global tables only. A saga cannot handle it.
- Copy `MaterialRepriced` in `tests/Reference/Widgets`.
