# HTTP

The HTTP contract is layer 1: strict, checked by the committed OpenAPI document, Spectral, oasdiff and the Api tests. Everything else in this area
is checked by the build or a test; the failure message names the rule id. To find where a rule is checked, search the repo for its id.

- HTTP-08 · Caller-scoped routes under `/me` or `/sessions/current`
- HTTP-14 · Every list that can grow pages with platform `Page<T>`
- HTTP-25 · Every enumerated value is `{code, name}`
- SEC-05 · not-found outranks forbidden; malformed ids look unknown
- SEC-06 · Account flows never reveal whether an account exists
- SEC-09 · Personal data travels in bodies, never URLs
- HTTP-11 · Optimistic concurrency with an optional `If-Match`; never 428
- SEC-16 · An open route that will need auth carries `// TODO(auth): <who>`

## HTTP-08 · Caller-scoped routes under `/me` or `/sessions/current`

- **Rule:** what belongs to the caller is reached through `/me/...` (or `/sessions/current`), never through the caller's own id in the path.
- **Why:** the client never handles its own id, and a route cannot be pointed at someone else's.

## HTTP-14 · Every list that can grow pages with platform `Page<T>`

- **Rule:** a list whose size depends on data pages from the first version, with the platform's `Page<T>` shape; only closed, small sets answer
  whole.
- **Why:** adding paging later is a breaking change.

## HTTP-25 · Every enumerated value is `{code, name}`

- **Rule:** an enumerated value travels as `{ "code": "<stable snake_case>", "name": "<text in the negotiated language>" }`.
- **Why:** clients switch on the code and show the name, without a translation table of their own.

## SEC-05 · not-found outranks forbidden; malformed ids look unknown

- **Rule:** a resource the caller may not see answers like one that does not exist; a non-UUID id answers like an unknown id.
- **Why:** status codes must not reveal which ids exist.
- **Good:** 404 for another tenant's resource. **Bad:** 403 that confirms the id exists; 400 for `/owners/abc`.

## SEC-06 · Account flows never reveal whether an account exists

- **Rule:** registration never answers 409; log-in has one 401 for every failure; password reset and resend answer 202; code checks have one 422.
- **Why:** prevents account enumeration.

## SEC-09 · Personal data travels in bodies, never URLs

- **Rule:** personal ids and data go in request bodies, never paths or query strings.
- **Why:** URLs land in access logs, proxies, traces and browser history.
- **Bad:** `GET /owners?email=...`.

## SEC-16 · An open route that will need auth carries `// TODO(auth): <who>`

- **Rule:** a route that must be restricted but cannot be yet carries `// TODO(auth): <who may call it>` above its mapping.
- **Why:** every open-by-necessity route stays findable when access control arrives.

## HTTP-11 · Optimistic concurrency with an optional `If-Match`; never 428

- **Rule:** a resource that can be edited concurrently returns a strong `ETag` from its version (`xmin`). A write that sends `If-Match` gets
  `412` when the version moved; a write without it is accepted (last write wins), never answered with `428`.
- **Why:** clients that care get lost-update protection; simple clients are not forced into a read before every write.
