#!/usr/bin/env bash
# Runs the tests of the Worker that prepares the pictures: it resizes real ones in the simulator of Cloudflare.
set -euo pipefail
cd "$(dirname "$0")/../../deploy/cloudflare/pictures"
npm ci --no-audit --no-fund
npm test
