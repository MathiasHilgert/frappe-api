# Known tool pitfalls (read before you start; each one already cost a writer several attempts)

Only tool behavior lives here. How code is written is in frappe-conventions, never in this file.

- StyleCop SA1201 reports a location-less "A <unknown> should not follow a field" for a C# 14 `extension(...)` block placed after fields or consts:
  put extension blocks first in the class.
- `dotnet format style --severity info` without `--diagnostics` also applies IDE0005 and deletes usings that global usings need; always pass explicit
  `--diagnostics`.
- `dotnet format whitespace` alone misses analyzer and import-order failures: run `dotnet format Frappe.slnx --verify-no-changes --include <files>`
  (one command).
- rtk condenses build output: a build that looks green may have failed; read the error count line, and rerun the tests after any format pass.
- `dotnet ef migrations add` in a fresh worktree fails with NETSDK1004 until `dotnet restore` of the module project that holds the DbContext.
- `dotnet ef migrations add` names a class `_<timestamp>_<Name>` when the name starts with a digit: start names with a letter, or rename the class
  in the migration and its Designer. After a rebase over another migration of the same module, the Designer's BuildTargetModel must equal the
  snapshot.
- Squawk accepts `SET NOT NULL` only after a validated `CHECK (col IS NOT NULL)` in the concatenated migration SQL.
- TUnit: `Assert.Throws<T>(Action)` returns the exception synchronously, so a throw can be the Act and be asserted afterwards.
- Central package management: every package version, test packages included, lives in `Directory.Packages.props`.
- Shared test helpers live in `tests/Shared/Frappe.Testing` and `tests/Shared/Frappe.Testing.Containers`.
- The skills folder and the feature journal exist only in the main checkout: read them by absolute path from the worktree.
- A PR title and every commit need a lower-case scope even for `ci` (`ci(migrations): …`); the conventions check fails `ci: …`.
- Commit messages carry no trailers (no Co-Authored-By, no Claude-Session, no AI attribution); CI rejects them.
- zsh does not word-split `$files`: run multi-file commands through `bash -c` or arrays; quote `--include='*.cs'` globs.
- Run `node .github/scripts/line-length.mjs` (150 characters) before committing; `scripts/gate/gate.sh` runs it as a step.
- A slice copied into another branch loses the coverage that module tests gave it: measure changed-line coverage with `scripts/gate/coverage.sh`
  before committing (CI fails under 80%).
- The secret scan (gitleaks, `generic-api-key`) flags committed high-entropy placeholders: write them as base64 of text starting with
  `local-only-` (allow-listed in `.gitleaks.toml`), never a random-looking string.
- `test-class.sh` kills a test class at 60 s. When the timeout hits, read the log before running it again; three reruns of a hanging class cost a
  correction 6 minutes once.
