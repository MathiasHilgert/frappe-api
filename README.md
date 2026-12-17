# Frappe API

The backend foundation of Frappe, a multi-tenant SaaS, built as a modular monolith on .NET 11 and C# 15.

## Requirements

- .NET SDK 11.0.100 (pinned in `global.json`)
- [just](https://github.com/casey/just)
- Docker with Compose
- Node.js 24, only to check commit messages and migrations on your machine

## Getting started

```sh
just restore
just check
```

Run `just` to list every recipe. Start a module with `just new module Orders --owner @team`; every other
task has a recipe in [docs/](docs/README.md), and
[what CI checks](docs/guides/pull-requests.md) has its own page. Rules for contributors and agents are in [AGENTS.md](AGENTS.md), and what
proves each guarantee in [docs/proofs.md](docs/proofs.md).

## Layout

| Path | Holds |
| --- | --- |
| `eng/` | Build props and targets, pinned package versions, banned APIs, commit scopes, scripts |
| `src/` | Hosts, platform projects, modules and tools |
| `tests/` | Platform tests, the reference module and architecture tests |
| `docs/` | Guides and per-task recipes |
| `deploy/` | Compose files and the Dockerfile |
