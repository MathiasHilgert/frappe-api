#!/usr/bin/env bash
# Fails when any given file (commit messages, a PR title, a PR body) carries AI attribution.
# Usage: check-ai-attribution.sh <file>...
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
patterns="$(grep -Ev '^[[:space:]]*(#|$)' "$root/eng/ai-attribution-patterns.txt")"

if [[ "$#" -eq 0 ]]; then
  echo "usage: check-ai-attribution.sh <file>..." >&2
  exit 2
fi

status=0
for file in "$@"; do
  if matches="$(grep -Ein -e "$patterns" -- "$file")"; then
    while IFS= read -r match; do
      echo "error: AI attribution found in '$file' at line ${match%%:*}: ${match#*:}" >&2
    done <<< "$matches"
    status=1
  fi
done

if [[ "$status" -eq 0 ]]; then
  echo "AI attribution check passed."
fi

exit "$status"
