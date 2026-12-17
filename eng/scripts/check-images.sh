#!/usr/bin/env bash
# Fails when an image runs as root or has a fixable vulnerability of high or critical severity.
# Usage: check-images.sh <image>...
set -euo pipefail

# renovate: datasource=docker depName=ghcr.io/aquasecurity/trivy
trivy_version="0.77.0"

status=0
for image in "$@"; do
  # A clean machine has not pulled it yet.
  docker image inspect "$image" >/dev/null 2>&1 || docker pull --quiet "$image" >/dev/null
  user="$(docker image inspect --format '{{.Config.User}}' "$image")"
  case "${user%%:*}" in
    "" | 0 | root)
      echo "error: $image runs as root." >&2
      status=1
      ;;
  esac

  # --ignore-unfixed: a finding nobody can act on would only teach people to ignore the check.
  if ! docker run --rm --volume /var/run/docker.sock:/var/run/docker.sock:ro --volume frappe-trivy:/root/.cache/trivy \
    "ghcr.io/aquasecurity/trivy:$trivy_version" image --scanners vuln --severity HIGH,CRITICAL --ignore-unfixed \
    --exit-code 1 --no-progress --quiet "$image"; then
    echo "error: $image has vulnerabilities that a newer version fixes." >&2
    status=1
  fi
done

[[ "$status" -eq 0 ]] && echo "Image check passed."
exit "$status"
