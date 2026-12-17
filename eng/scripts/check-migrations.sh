#!/usr/bin/env bash
# Fails when a migration that the base checkout does not have would break the running version or lock a table.
# Usage: check-migrations.sh <base checkout> [--approved]   (--approved reports and does not fail)
#        check-migrations.sh --sql <file>                   (checks one SQL file)
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# renovate: datasource=npm depName=squawk-cli
squawk_version="2.75.0"

squawk() {
  npx --yes "squawk-cli@$squawk_version" --config "$root/eng/squawk.toml" "$@"
}

if [[ "${1:-}" == "--sql" ]]; then
  squawk "$2"
  exit
fi

base="$(cd "$1" && pwd)"
approved="${2:-}"
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT

# The migrations of a module, oldest first, without the designer and snapshot files.
migrations() {
  find "$1" -maxdepth 1 -name '[0-9]*_*.cs' ! -name '*.Designer.cs' -printf '%f\n' 2> /dev/null | sed 's/\.cs$//' | sort
}

status=0
while IFS= read -r folder; do
  relative="${folder#"$root"/}"
  module="$(basename "$(dirname "$(dirname "$folder")")")"
  module="${module#Frappe.}"
  module="${module%.Infrastructure}"

  before="$(migrations "$base/$relative" || true)"
  after="$(migrations "$folder")"
  rewritten="$(comm -23 <(printf '%s\n' "$before") <(printf '%s\n' "$after") | sed '/^$/d')"
  if [[ -n "$rewritten" ]]; then
    echo "error: $module: a migration that was merged is never renamed or deleted: $rewritten" >&2
    status=1
    continue
  fi

  last="$(printf '%s\n' "$before" | tail -n 1)"
  added="$(comm -13 <(printf '%s\n' "$before") <(printf '%s\n' "$after"))"
  [[ -z "$added" ]] && continue
  if [[ -n "$last" && "$(printf '%s\n' "$added" | head -n 1)" < "$last" ]]; then
    echo "error: $module: $(printf '%s\n' "$added" | head -n 1) is older than $last, which is already merged: add it again." >&2
    status=1
    continue
  fi

  echo "$module: checking" $added
  sql="$scratch/$module.sql"
  dotnet run --project "$root/src/Tools/Frappe.Cli" -- migration script "$module" ${last:+--after "$last"} > "$sql"
  squawk "$sql" || status=1
done < <(find "$root/src/Modules" "$root/tests/Reference" -type d -path '*/Persistence/Migrations' -not -path '*/obj/*' 2> /dev/null | sort)

if [[ "$status" -ne 0 && "$approved" == "--approved" ]]; then
  echo "Migration check: the findings above were approved."
  exit 0
fi
if [[ "$status" -ne 0 ]]; then
  echo "error: expand first and contract in a later release (docs/recipes/change-the-schema.md), or ask the owner for the \`status: breaking-approved\` label." >&2
  exit 1
fi
echo "Migration check passed."
