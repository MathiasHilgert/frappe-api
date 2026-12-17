#!/usr/bin/env bash
# Fails when a secret is in the history of the repository, or in a folder.
# Usage: check-secrets.sh            (every commit; needs a full Git checkout)
#        check-secrets.sh <folder>   (the files as they are)
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# renovate: datasource=docker depName=ghcr.io/gitleaks/gitleaks
gitleaks_version="v8.30.1"

if [[ "$#" -eq 1 ]]; then
  target="$(cd "$1" && pwd)"
  mode=dir
elif [[ -d "$root/.git" ]]; then
  target="$root"
  mode=git
else
  echo "error: this is not a Git checkout; name a folder to scan." >&2
  exit 2
fi

# The findings are redacted: a log is not a better place for a secret.
docker run --rm --network none --volume "$target:/scan:ro" \
  --env GIT_CONFIG_COUNT=1 --env GIT_CONFIG_KEY_0=safe.directory --env GIT_CONFIG_VALUE_0=/scan \
  "ghcr.io/gitleaks/gitleaks:$gitleaks_version" "$mode" /scan --redact --no-banner --verbose
echo "Secret check passed."
