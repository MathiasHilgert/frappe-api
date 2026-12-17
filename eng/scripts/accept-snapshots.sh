#!/usr/bin/env bash
# Accepts every snapshot the last test run found different. Review the diff before committing: it is the contract.
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.."
accepted=0
while IFS= read -r -d '' received; do
    mv "$received" "${received/.received./.verified.}"
    echo "accepted ${received/.received./.verified.}"
    accepted=$((accepted + 1))
done < <(find tests -name '*.received.*' -not -path '*/bin/*' -not -path '*/obj/*' -print0)
echo "$accepted snapshot(s) accepted."
