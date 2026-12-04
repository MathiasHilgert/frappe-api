# Craft

Code hygiene is the build: warnings are errors, and `dotnet format` and the analyzers run in CI. If the build passes, do not re-review it.
Everything else in this area is checked by the build or a test; the failure message names the rule id. To find where a rule is checked, search the
repo for its id.

- CRAFT-13 · Guard clauses, one abstraction level per method, BCL before hand-rolled code
- OBS-14 · Log at the level of what happened

## CRAFT-13 · Guard clauses, one abstraction level per method, BCL before hand-rolled code

- **Rule:** return or throw early instead of nesting; keep each method at one level of abstraction; use the BCL or an existing dependency before
  writing a helper.
- **Why:** flat code reads top to bottom; hand-rolled copies of the BCL carry their own bugs.
- **Good:** `ArgumentNullException.ThrowIfNull(meters);`.

## OBS-14 · Log at the level of what happened

- **Rule:** a business rejection (a `Result` failure) is `Information` or not logged; an unexpected exception is `Error`; a degraded but
  handled dependency is `Warning`; `Debug` only for detail nobody needs in production. Logs never carry personal data or secrets.
- **Why:** alerts and dashboards read levels; a rejected login at `Error` drowns the real incidents.
- **Bad:** `LogError` when an order is rejected because the table is closed.
