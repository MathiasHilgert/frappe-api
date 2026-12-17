# Frappe API: rules for agents

Frappe API is the backend foundation of a multi-tenant SaaS, built as a modular monolith on .NET 11 and C# 15.
This file lists the rules that are never negotiable. [docs/](docs/README.md) holds a recipe per task, and guides.

## Non-negotiable rules

- **Layer purity.** Domain and Application reference no third-party package: only the BCL and the platform's
  building-block projects. A library is always reached through a port that Application declares.
- **The reference matrix is law.** Never add a project reference that the matrix forbids; modules see each other only
  through Contracts.
- **Only pinned dependencies.** Every package is pinned in `eng/Directory.Packages.props`. Stop and ask before adding
  one. Licenses are permissive only (MIT, Apache-2.0, BSD, PostgreSQL, ISC, Zlib).
- **Never use:** MediatR or any mediator, MassTransit, Wolverine, FluentValidation, AutoMapper, Mapperly, generic
  repositories, the Specification pattern, Vogen, ErrorOr, controllers, FastEndpoints, Swashbuckle, OData, Hangfire,
  Serilog, Moq, EF Core InMemory, SQLite in tests, Respawn, Aspire, user-secrets.
- **Never name a project** Common, Shared, Utils or BuildingBlocks.
- **Code conventions.** `internal sealed` by default; file-scoped namespaces; one type per file; primary constructors
  for injection; `TimeProvider` for all time access; a `CancellationToken` as the last parameter of every public async
  method; no `ConfigureAwait(false)` in application code.
- **Warnings are errors.** Every suppression carries a justification. Never weaken a verification to get a green build.
- **Banned APIs** are listed in `eng/BannedSymbols.txt`.
- **Language.** Code, comments, identifiers, documentation, commit messages and PR text are in English.
- **Commits** follow Conventional Commits with a scope from `eng/commit-scopes.txt` and never carry AI attribution.

## Working in the repository

1. Find the recipe of the task in [docs/README.md](docs/README.md), and read only that one.
2. Create the code with `just new ...`. Never write by hand what it generates; change what it generated.
3. Write the failing test first, then the rule.
4. Read every snapshot that changed before `just accept-snapshots`: clients and other modules depend on it.
5. Run `just check` before reporting the work as done.

| Need | Go to |
| --- | --- |
| Where code goes and what it may reference | [docs/guides/layers.md](docs/guides/layers.md) |
| Which test to write and how to run it | [docs/guides/testing.md](docs/guides/testing.md) |
| A complete example of anything | `tests/Reference/Widgets` |
| Which test or check holds a guarantee | [docs/proofs.md](docs/proofs.md) |

- `just` is the single entry point for development tasks; run `just` to list the recipes.
- The repository root holds only the files in `eng/root-allowlist.txt`.
- When the rules above, the brief of a task and the code disagree, stop, describe the gap and ask.
