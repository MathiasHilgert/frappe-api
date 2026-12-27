#!/usr/bin/env bash
# Fails when the repository root holds an entry that is not in eng/root-allowlist.txt.
# Walks the filesystem, so it works with or without a Git checkout.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
allowlist="$root/eng/root-allowlist.txt"

# Local-only entries that never reach a clean checkout.
local_only=(.git .idea .vs .vscode .codegraph .agents .atl .claude forge odd artifacts TestResults StrykerOutput)

status=0
while IFS= read -r entry; do
  name="$(basename "$entry")"

  for ignored in "${local_only[@]}"; do
    if [[ "$name" == "$ignored" ]]; then
      continue 2
    fi
  done

  if ! grep -Fxq -- "$name" "$allowlist"; then
    echo "error: '$name' is not allowed at the repository root (see eng/root-allowlist.txt)." >&2
    status=1
  fi
done < <(find "$root" -mindepth 1 -maxdepth 1 | sort)

if [[ "$status" -eq 0 ]]; then
  echo "Root allowlist check passed."
fi

exit "$status"
