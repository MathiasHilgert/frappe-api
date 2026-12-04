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
    mapfile -t projects < <(find tests -name '*Tests.csproj' -not -path '*/bin/*' -not -path '*/obj/*' | sort); \
    echo "Found ${#projects[@]} test project(s)"; \
    [ "${#projects[@]}" -gt 0 ] || { echo "No test project found" >&2; exit 1; }; \
    for project in "${projects[@]}"; do dotnet run --project "$project" --no-build; done

# The checks CI runs on the code itself: formatting, line length, spelling and Markdown (typos and markdownlint-cli2 when installed)
lint:
    dotnet format Frappe.slnx --verify-no-changes
    node .github/scripts/line-length.mjs
    if command -v typos > /dev/null; then typos --config eng/typos.toml; else echo "typos is not installed; skipped"; fi
    if command -v markdownlint-cli2 > /dev/null; then markdownlint-cli2 --config eng/markdownlint-cli2.jsonc "**/*.md"; else echo "markdownlint-cli2 is not installed; skipped"; fi

# Run the tests of .github/scripts: the title, commit and branch conventions, line length, and which checks a change affects
conventions:
    node --test .github/scripts/*.test.mjs
