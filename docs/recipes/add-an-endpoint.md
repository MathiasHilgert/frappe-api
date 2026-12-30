# Add an endpoint

`just new command` and `just new query` already create one. Use this for a use case that has none, or to make it again
after its parameters changed:

```sh
just new endpoint Orders ServeOrder --noun Service
```

It reads the command as it is now and creates the endpoint, the request record and the tests. It overwrites nothing, so
delete the old ones first.

## Then

1. Check [the names of the route](#names-of-a-route). It is permanent once a client uses it.
2. Run the tests, then `just accept-snapshots`, then `just check`.

## Rules

- A command that runs over HTTP needs a `[Permission]`, or is `[Public]` or `[Self]` on a route of no business. A
  `[System]` one is refused.
- While a business is closing or suspended its owners only look. `[EvenWhenStopped]` lets a command through all the same:
  only for what protects a person, as `HideAddress` and `HideStop` do.
- A delicate change adds `[StepUp]` to the message: the person must have proven who they are in the last five minutes. Otherwise the
  platform answers 403 with `platform.request.reauthentication_required`, and changes nothing.
- What creates requires an `Idempotency-Key`; what changes one aggregate takes an `If-Match`. What replaces a text or a form that
  several people edit requires it, with `RequireIfMatch()`: without it the answer is 428, and nobody erases the work of
  another in silence.
- The request reports every invalid field at once, through `RequestValidator`.
- A `PATCH` changes what is sent and leaves the rest. When a field may be emptied, `null` takes it away and leaving it
  out keeps it: the request is a `PartialRequest`, which knows one from the other. Copy `EditProfileRequest`.
- A list with a limit is refused whole when it is longer, before anything in it is looked at.
- The endpoint holds no rule and opens no transaction.

## Names of a route

- Its start says whose it is: `/me/...` of the caller, `/businesses/{businessId}/...` of a business, and anything else of
  everybody or of whoever holds a link.
- What comes next belongs to one module, which no route names. Two modules with the same name stop the start: change
  the one of the second in its endpoint, `/kitchen-orders`.
- A name says what the thing is without its context: `owner-invitations`, because employees are invited too.
- A thing has the same name in the route, the table, the event and the error.
- A thing is a plural noun. What happens to one is a `POST` to the noun of what happens: `/orders/{orderId}/service`,
  never `/serve`. `DELETE` takes a thing away, and never undoes something that happened.

## A route of no business

Every route of a business lives below it: `/v1/businesses/{businessId}/orders`. A catalogue everyone reads the same, such
as countries, lives at `/v1/countries`: its endpoint implements `IGlobalEndpoint` instead of `IEndpoint`, and nothing
else changes.

- Its use case is `[Public]`, or `[Self]` when it is of whoever is signed in: a permission is granted inside a business.
  Anything else stops the start.
- It runs in no tenant, so it reads only global tables: every other table answers no rows. The exception is
  [the one whose work belongs to a business](#a-route-of-no-business-whose-work-belongs-to-one).
- Its route starts with its resource. `/v1/businesses` alone is the collection of all of them, which only the module that
  owns the tenants maps; what is below it is of one business, and is never global.
- It is answered in the language of the request, and takes no `Idempotency-Key`, unless
  [its work belongs to a business](#a-route-of-no-business-whose-work-belongs-to-one).
- What it caches goes under `CacheKeys.Global` or `CacheKeys.GlobalLocalized`: every business is served the same value.
  What comes from a private table is never cached. Only work in no tenant keeps such a value. The work of a business is served it when it is there, creates its own
  and keeps nothing when it is not, and drops it after changing what it copies.

Copy `ListMaterials`, in `tests/Reference/Widgets`.

### What is the caller's own

`/v1/me/technician` answers each person with their own. The message is `[Self]` and names nobody: its handler takes the
person from `ICurrentPrincipal`. Nobody without a session gets there, and no permission is asked, so below a business it
is refused: what is done there asks for one.

A message that has to name a thing, such as one of the caller's sessions, looks for it by its id and the person's
together. Somebody else's answers 404, and a test with two people proves it: nothing in the platform can check it.

The route declares the 403, 404 and 409 it can answer, with `ProblemBody.Response`. Copy `NameBackup`, in
`tests/Reference/Widgets`.

### A route of no business whose work belongs to one

Whoever creates a business, or accepts an invitation to one, names none in the route: they are not in it yet. The work is
still of that business, with its rows, its audit and its events. The endpoint says which port of its module finds it:

```csharp
.WorksInFoundTenant((IInvitedBusinesses invited, TenantClue clue, CancellationToken token) =>
    invited.OfAsync(clue.Id("invitationId"), clue.Caller, token))
```

- The platform asks once for each request, before the unit of work opens, and from there on the run is inside that
  business. An error of the port is the answer, and nothing runs.
- The message is `[Self]`: whoever has no session is answered 401 and the port is not asked. A session pinned to another
  business gets 404.
- The port answers only for the caller: it looks for the invitation by its id and the person's together, and for a key by
  the key and the person's. Somebody else's is not found, unless whoever asks holds something that already told them of it:
  an invitation answers `other_address` to another account of the person it was sent to, who would not know why. Without the person, anybody signed in would enter the business,
  and two people with the same key would share one. A test with two people proves it.
- The port reads only tables of no business. What it read may change before the handler runs, so the handler checks
  again whatever it depends on.
- It may require an `Idempotency-Key`, and then the module keeps it: the platform keeps the keys inside a business, and
  this one may never be born. The handler reads it from `ICurrentRequestKey`, saves it with the person and the work, and
  answers `RequestKeyErrors.Reused` when its hash is another. A handler that never takes the key stops the start.
