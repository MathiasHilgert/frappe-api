# Frappé developer commands. `just` lists them.
set shell := ["bash", "-euo", "pipefail", "-c"]

# List the commands
default:
    @just --list

# Build the solution (warnings are errors)
build:
    dotnet build Frappe.slnx

# Format the code the way CI checks it
format:
    dotnet format Frappe.slnx

# Run every test app
test: build
    for project in $(find tests -name '*Tests.csproj' -not -path '*/bin/*' -not -path '*/obj/*' | sort); do \
      dotnet run --project "$project" --no-build; \
    done
