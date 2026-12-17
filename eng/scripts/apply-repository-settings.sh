#!/usr/bin/env bash
# Applies the repository settings and the main branch ruleset that live as code under .github/.
# Run by a repository administrator: apply-repository-settings.sh <owner>/<repository>
set -euo pipefail

if [[ "$#" -ne 1 ]]; then
  echo "usage: apply-repository-settings.sh <owner>/<repository>" >&2
  exit 2
fi

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
repository="$1"

gh api --method PATCH "repos/$repository" --input "$root/.github/repository-settings.json" > /dev/null

ruleset_id="$(gh api "repos/$repository/rulesets" --jq '.[] | select(.name == "main") | .id')"
if [[ -n "$ruleset_id" ]]; then
  gh api --method PUT "repos/$repository/rulesets/$ruleset_id" --input "$root/.github/rulesets/main.json" > /dev/null
else
  gh api --method POST "repos/$repository/rulesets" --input "$root/.github/rulesets/main.json" > /dev/null
fi

echo "Repository settings and the main ruleset were applied to $repository."
