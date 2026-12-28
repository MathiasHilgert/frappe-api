# Single entry point for development tasks. Recipes hold no logic:
# they call dotnet, Docker Compose or the frappe CLI.

set shell := ["bash", "-euo", "pipefail", "-c"]

# List the available recipes.
default:
    @just --list

# Restore local tools and packages.
restore:
    dotnet tool restore
    dotnet restore Frappe.slnx

# Build the solution with analyzers and warnings as errors.
build:
    dotnet build Frappe.slnx

# Run tests: `just test` for everything, or `just test unit|architecture|integration|quarantine` for one kind.
test kind="all": build
    eng/scripts/test.sh {{ kind }}

# Mutate the code and fail below the minimum scores: `just mutation --all`, or `--project Frappe.Platform.Domain`.
mutation *args: restore
    eng/scripts/mutation.py {{ args }}

# Work with a module's migrations: `just migration add Widgets AddColor`.
migration action module name:
    dotnet run --project src/Tools/Frappe.Cli -- migration {{ action }} {{ module }} {{ name }}

# Create code: `just new module Orders --owner @team`, or command, query, event, subscriber, job, saga, endpoint.
[positional-arguments]
new *args:
    @dotnet run --project src/Tools/Frappe.Cli -- new "$@"

# Accept the snapshots the last test run found different; review the diff before committing it.
accept-snapshots:
    eng/scripts/accept-snapshots.sh

# Start the local infrastructure (PostgreSQL, NATS, telemetry); hosts run from the IDE or `just run <host>`.
up: local-init
    docker compose --file deploy/compose.yaml up --build --wait

# Start the infrastructure and the four hosts in containers, as in production.
up-all: local-init
    docker compose --file deploy/compose.yaml --profile apps up --build --wait

# Stop the local environment and keep its data.
down: local-init
    docker compose --file deploy/compose.yaml --profile apps down

# Stop the local environment and delete its data and its secrets: the next `just up` starts from nothing.
reset:
    dotnet run --project src/Tools/Frappe.Cli -- local init --force
    docker compose --file deploy/compose.yaml --profile apps down --volumes

# Run one host against the local infrastructure: `just run Api` (or Worker, Jobs, Migrator).
run host:
    @just --dotenv-path deploy/.env _run {{ host }}

# The local secrets reach only a host started on purpose, never the build or the tests.
_run host:
    dotnet run --project src/Hosts/Frappe.{{ host }}

# Create the local secrets (deploy/.env, NATS certificates and keys) unless they already exist.
local-init:
    dotnet run --project src/Tools/Frappe.Cli -- local init

# Format all C# with CSharpier.
format:
    dotnet csharpier format .

# Fail when any file is not formatted.
format-check:
    dotnet csharpier check .

# Fail when the repository root holds a file outside the allowlist.
check-root:
    eng/scripts/check-root-allowlist.sh

# Fail when a warning suppression carries no justification.
check-suppressions:
    eng/scripts/check-suppressions.sh

# Fail when a module has no owner in CODEOWNERS.
check-codeowners:
    eng/scripts/check-codeowners.sh

# Fail when the local secrets are not gitignored.
check-env:
    eng/scripts/check-env-ignored.sh

# Fail when the production Compose file drifts from the local one.
check-compose:
    eng/scripts/check-compose.py

# Fail when the tool cannot load the modules that ship: `just contracts`, `just alerts` and the generators need them.
check-tool:
    @dotnet run --project src/Tools/Frappe.Cli -- contracts export >/dev/null

# Fail when a locked package has a license outside eng/licenses.json.
check-licenses:
    eng/scripts/check-licenses.py

# Compare the contracts with another checkout, as CI does with main: `just check-contracts ../main`.
check-contracts base:
    eng/scripts/contract-changes.py {{ base }} . --digest /dev/stdout

# Check the SQL of the migrations another checkout does not have, as CI does with main (needs Node).
check-migrations base:
    eng/scripts/check-migrations.sh {{ base }}

# Build the images of the four hosts, and fail when one runs as root or has a fixable vulnerability.
check-images:
    docker buildx bake --file deploy/docker/docker-bake.hcl --load
    eng/scripts/check-images.sh frappe-api frappe-worker frappe-jobs frappe-migrator

# Ask the environment `just up-all` started what a client and an operator would ask first.
smoke:
    eng/scripts/smoke-test.py

# Print the Prometheus alert rules: the baseline, one set per declared [Slo], and each module's [Alert].
alerts:
    @dotnet run --project src/Tools/Frappe.Cli -- alerts

# Print the JSON schema of every integration event and asynchronous command.
contracts:
    @dotnet run --project src/Tools/Frappe.Cli -- contracts export

# Prove that every repository check passes on good input and fails on bad input (needs Node, Docker and a network).
check-scripts:
    eng/scripts/tests/run.sh --with-network

# Run the tests of the Worker that prepares the pictures, in the simulator of Cloudflare (needs Node and a network).
test-pictures:
    eng/scripts/test-pictures.sh

# Generate two modules with every kind of artifact into a scratch copy, build it and run their tests.
check-scaffold:
    eng/scripts/check-scaffold.sh

# Run every local verification of the fast gate.
check: format-check check-root check-suppressions check-codeowners check-env check-compose check-tool check-scripts test-pictures test check-licenses
