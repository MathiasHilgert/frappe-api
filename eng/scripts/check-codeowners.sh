#!/usr/bin/env bash
# Fails when a module has no owner for its src and tests paths in .github/CODEOWNERS.
# Usage: check-codeowners.sh [repository-root]
set -euo pipefail

root="${1:-$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)}"
codeowners="$root/.github/CODEOWNERS"

status=0
if [[ -d "$root/src/Modules" ]]; then
  while IFS= read -r module_dir; do
    module="$(basename "$module_dir")"
    for path in "/src/Modules/$module/" "/tests/Modules/$module/"; do
      if ! grep -Eq "^${path}[[:space:]]+@[^[:space:]]+" "$codeowners" 2>/dev/null; then
        echo "error: module '$module' has no owner for '$path' in .github/CODEOWNERS." >&2
        status=1
      fi
    done
  done < <(find "$root/src/Modules" -mindepth 1 -maxdepth 1 -type d | sort)
fi

if [[ "$status" -eq 0 ]]; then
  echo "CODEOWNERS check passed."
fi

exit "$status"
