#!/usr/bin/env bash
# Fails when the local secrets could be committed: deploy/.env and deploy/local/ must be gitignored, and neither
# may be an exception re-included later in the file.
set -euo pipefail

root="${1:-$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)}"
ignore="$root/.gitignore"
status=0

for entry in "deploy/.env" "deploy/local/"; do
  if ! grep -qxF "$entry" "$ignore"; then
    echo "error: .gitignore does not ignore $entry, where local secrets live." >&2
    status=1
  fi
  if grep -qxF "!$entry" "$ignore"; then
    echo "error: .gitignore re-includes $entry." >&2
    status=1
  fi
done

if [[ ! -f "$root/deploy/.env.example" ]]; then
  echo "error: deploy/.env.example is missing; it is the versioned description of deploy/.env." >&2
  status=1
fi

exit "$status"
