#!/usr/bin/env bash
# Runs a command and warns, without failing, when it takes longer than its budget.
# Usage: within-budget.sh <seconds> <name> <command>...
set -uo pipefail

budget="$1" name="$2"
shift 2
started="$SECONDS"
"$@"
status=$?
elapsed=$((SECONDS - started))

echo "$name took ${elapsed}s of ${budget}s."
if [[ "$elapsed" -gt "$budget" ]]; then
  echo "::warning title=Over budget::$name took ${elapsed}s and its budget is ${budget}s. Read the binary log before adding more work."
fi
exit "$status"
