# React to an event

A subscriber runs a command. Create the command, then what triggers it:

```sh
just new command Orders CloseOrder --aggregate Order --system
just new subscriber Orders CloseOrder --on OrderServedV1
```

An event of another module is named with it: `--on Kitchen.TicketServedV1`. The reference to its Contracts is added.

The tool maps the command's parameters to the event by name. When the event has nothing for one of them, it says which.

## Then

1. Decide which errors are not failures here, and declare them on the subscriber:

   | Attribute | When |
   | --- | --- |
   | `[AlreadyHandled(code)]` | The change was made before: the message is done |
   | `[RetryOn(code)]` | What it needs may not have arrived yet: try again |
   | `[LatestStateOnly]` | Only the newest version of the aggregate matters |
   | `[AtOnce(4)]` | It is heavy, or waits for somebody slow: a host handles that many at once, and the rest waits in the stream |

2. [Add the migration](change-the-schema.md) of the command, then run `just check`.

## Rules

- Every message can arrive twice, and out of order. The inbox drops the repeated one; the order is yours to handle.
- A domain error dead-letters the message at once, unless it is declared above.
- A scheduled message that was given up on is sent again for a day, so its dead letter may be handled already. To replay it
  is harmless: the inbox drops it.
- A dead letter waits 28 days to be replayed, and an event a stopped consumer has not read waits 7. Both are then gone.
- Never replay a message that was first sent more than 36 days ago, not even one replayed before: whoever handled it no
  longer remembers it.
- Whoever keeps a copy of what another module has starts by reading it whole from its facade, page by page. Each item
  carries the version of its events, so an event that is older than the copy is dropped. An event with the whole aggregate
  repairs the ones that were lost before it, and a version that is skipped means nothing: not every change is told. Read it
  all again only when events are gone, as after a consumer was stopped for more than 7 days, and drop what it no longer
  brings. `IBranchesFacade.ListAsync` is one to copy.
- The subscriber holds no rule: it maps and calls the handler.
- A message that a saga handles has no subscriber of its own in the same module.
- The subscriber of a [global event](publish-an-integration-event.md#an-event-of-no-business) runs in no tenant: its
  command is `[System]` and changes global tables only. The generated test delivers the event inside a tenant: take
  the tenant out of its envelope, as `GlobalMessageTests` does.
