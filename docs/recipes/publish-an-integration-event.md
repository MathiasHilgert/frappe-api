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
- The name in `[Event("...")]` is permanent, whatever happens to the class.
