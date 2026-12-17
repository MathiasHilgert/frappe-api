#!/usr/bin/env bash
# Runs the pinned commitlint with the repository configuration.
# Usage: commitlint.sh --message-file <file>   lint one message read from a file (needs no Git checkout)
#        commitlint.sh <commitlint arguments>   for example --from <base> --to <head>
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# renovate: datasource=npm depName=@commitlint/cli
version="21.3.0"

run() {
  npx --yes \
    --package "@commitlint/cli@$version" \
    --package "@commitlint/config-conventional@$version" \
    -- commitlint --config "$root/.github/commitlint.config.mjs" "$@"
}

if [[ "${1:-}" == "--message-file" ]]; then
  run < "$2"
else
  run "$@"
fi
