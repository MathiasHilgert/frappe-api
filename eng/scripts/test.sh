#!/usr/bin/env bash
# Runs the tests that are already built, the same way on a machine and in CI.
# Usage: test.sh all|unit|architecture|integration   the blocking tests of a kind
#        test.sh project <test project name>         the blocking tests of one project
#        test.sh quarantine                          only the quarantined tests, of every kind
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.."
bin="tests/**/bin/Debug/net11.0"
blocking=(--treenode-filter '/*/*/*/*[Category!=Quarantine]')

run() {
  local modules="$1"
  shift
  dotnet test --no-build --test-modules "$modules" "$@"
}

case "${1:-all}" in
  all) run "$bin/*.Tests.dll;$bin/*.UnitTests.dll;$bin/Frappe.ArchitectureTests.dll;$bin/*.IntegrationTests.dll" "${blocking[@]}" ;;
  unit) run "$bin/*.Tests.dll;$bin/*.UnitTests.dll" "${blocking[@]}" ;;
  architecture) run "$bin/Frappe.ArchitectureTests.dll" "${blocking[@]}" ;;
  integration) run "$bin/*.IntegrationTests.dll" "${blocking[@]}" ;;
  project) run "$bin/${2:?name the test project}.dll" "${blocking[@]}" ;;
  # 8 means that a project had no test to run: most projects have no quarantined test.
  quarantine) run "$bin/*Tests.dll" --treenode-filter '/*/*/*/*[Category=Quarantine]' --ignore-exit-code 8 ;;
  *)
    echo "unknown kind of test: $1" >&2
    exit 2
    ;;
esac
