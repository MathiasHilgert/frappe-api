# Frappe API

REST API of the operating system for gastronomic businesses, built to revolutionize Latin America.

[![CI](https://github.com/MathiasHilgert/frappe-api/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/MathiasHilgert/frappe-api/actions/workflows/ci.yml)
[![.NET](https://img.shields.io/badge/.NET-11-512BD4)](https://dotnet.microsoft.com/)
[![C#](https://img.shields.io/badge/C%23-15-239120)](https://learn.microsoft.com/dotnet/csharp/)
[![PostgreSQL](https://img.shields.io/badge/PostgreSQL-18-4169E1)](https://www.postgresql.org/)
[![NATS](https://img.shields.io/badge/NATS-JetStream-27AAE1)](https://docs.nats.io/)
[![Conventional Commits](https://img.shields.io/badge/Conventional%20Commits-1.0.0-FE5196)](https://www.conventionalcommits.org/)
[![License](https://img.shields.io/badge/license-proprietary-red)](LICENSE)

## Table of contents

- [Overview](#overview)
- [Architecture](#architecture)
- [Guarantees](#guarantees)
- [Technology](#technology)
- [Getting started](#getting-started)
- [Development](#development)
- [Project layout](#project-layout)
- [Documentation](#documentation)
- [Contributing](#contributing)
- [License](#license)

## Overview

Frappe API is the backend foundation of a multi-tenant SaaS, built as a modular monolith on .NET 11 and C# 15.
It provides what every business module needs (tenant isolation, messaging, jobs, HTTP conventions and tooling). Its
first module is Geo: the catalogue of countries, their divisions and localities, currencies and languages every
business reads, the holidays of each place, and address suggestions. The second is
Identity: the accounts of people, who register and sign in with a mail address and a password, their sessions, their profile, and the terms they accept.
The third is Audit: who did what, when and to what in a business, for whoever may read it.
The fourth is Translations: it gives the other modules their texts in every language of the catalogue, and keeps none.
The fifth is Businesses: the tenants of the platform, who owns each one, and what it says of itself.
The sixth is Media: the pictures of every business, from whoever uploads one to where everybody sees it.
The seventh is Branches: the places of a business. For now it knows one thing, whether a branch is open at an instant.
`tests/Reference/Widgets` is a complete sample module.

## Architecture

One codebase runs as four processes. Modules see each other only through their contracts.

```mermaid
flowchart LR
    client[Client] --> api[API]
    api --> db[(PostgreSQL)]
    api --> cache[(Valkey)]
    db --> worker[Worker]
    worker <--> nats[(NATS JetStream)]
    jobs[Jobs] --> db
    migrator[Migrator] --> db
```

Each module is split into Domain, Application, Contracts, Infrastructure and Presentation. Which layer may reference
which is enforced by the build; see [layers](docs/guides/layers.md).

## Guarantees

| Guarantee | How it is held |
| --- | --- |
| A tenant never reads or writes another tenant's data | PostgreSQL row-level security |
| An event is published only if its change commits | Transactional outbox |
| A message delivered twice takes effect once | Inbox per subscriber |
| A retried request takes effect once | Idempotency keys |
| A stale write is refused | Row versions |
| Architecture rules are not optional | Analyzers, reference matrix and architecture tests |

The test behind each guarantee is listed in [docs/proofs.md](docs/proofs.md).

## Technology

| Area | Choice |
| --- | --- |
| Runtime | .NET 11, ASP.NET Core minimal APIs |
| Data | PostgreSQL 18, EF Core, PgBouncer |
| Messaging and jobs | NATS JetStream, Quartz |
| Cache | Valkey |
| Files | S3-compatible storage |
| Observability | OpenTelemetry, Grafana |
| Testing | TUnit, Testcontainers, Stryker |

## Getting started

### Prerequisites

- .NET SDK 11.0.100, pinned in `global.json`
- [just](https://github.com/casey/just)
- Docker with Compose
- Node.js 24, only to check commit messages and migrations on your machine

### Run it locally

```sh
just restore
just up            # infrastructure in containers
just run Migrator  # creates the schemas
just run Api       # or Worker, or Jobs
```

The first `just up` generates the local secrets. They are ignored by Git. More in the
[local environment guide](docs/guides/local-environment.md).

## Development

| Task | Command |
| --- | --- |
| List every recipe | `just` |
| Run the local verifications | `just check` |
| Run one kind of test | `just test unit` |
| Run mutation testing | `just mutation --all` |
| Create a module | `just new module Orders --owner @team` |
| Stop the local environment | `just down` |

## Project layout

| Path | Holds |
| --- | --- |
| `src/` | Hosts, platform projects, modules and tools |
| `tests/` | Platform and module tests, the reference module and architecture tests |
| `docs/` | Guides and per-task recipes |
| `deploy/` | Compose files and container images |
| `eng/` | Build settings, pinned packages, banned APIs and scripts |

## Documentation

Start at [docs/](docs/README.md): one recipe per task, plus guides on
[testing](docs/guides/testing.md) and [pull requests and releases](docs/guides/pull-requests.md).

## Contributing

This is a proprietary project and external contributions are not solicited. Maintainers and coding agents follow
[AGENTS.md](AGENTS.md): Conventional Commits, squash merges and a description on every pull request.

## License

Proprietary. Copyright (c) 2026 Nülled Software. All rights reserved. The code is visible, and no use is granted;
see [LICENSE](LICENSE).
