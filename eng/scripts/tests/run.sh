#!/usr/bin/env bash
# Proves that every repository check passes on a good input and fails on a bad one for the right reason.
# Usage: run.sh [--with-network]   (also proves the checks that download a tool: commitlint, Squawk, oasdiff, gitleaks...)
set -uo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
scripts="$root/eng/scripts"
fixtures="$scripts/tests/fixtures"
failures=0

# expect <pass|fail> <expected output fragment> <command>...
expect() {
  local outcome="$1" fragment="$2"
  shift 2
  local output status
  output="$("$@" 2>&1)"
  status=$?

  if [[ "$outcome" == "pass" && "$status" -ne 0 ]]; then
    echo "FAIL (expected pass): $*"
    echo "$output" | sed 's/^/    /'
    failures=$((failures + 1))
  elif [[ "$outcome" == "fail" && "$status" -eq 0 ]]; then
    echo "FAIL (expected failure): $*"
    failures=$((failures + 1))
  elif [[ "$outcome" == "fail" && "$output" != *"$fragment"* ]]; then
    echo "FAIL (failed for the wrong reason, expected '$fragment'): $*"
    echo "$output" | sed 's/^/    /'
    failures=$((failures + 1))
  else
    echo "ok   ($outcome): ${*#"$root"/}"
  fi
}

# expect_output <expected output> <command>...
expect_output() {
  local expected="$1"
  shift
  local output
  output="$("$@" 2>&1)"
  if [[ "$output" == "$expected" ]]; then
    echo "ok   (output): ${*#"$root"/}"
  else
    echo "FAIL (expected '$expected', got '$output'): $*"
    failures=$((failures + 1))
  fi
}

description="$scripts/check-description.py"
expect pass "" "$description" --kind pr "$fixtures/descriptions/pr-good.md"
expect fail "missing required section 'How to review'" "$description" --kind pr "$fixtures/descriptions/pr-missing-section.md"
expect fail "section 'How to review' is empty" "$description" --kind pr "$fixtures/descriptions/pr-empty-section.md"
expect fail "contains the placeholder 'N/A'" "$description" --kind pr "$fixtures/descriptions/pr-placeholder.md"
expect fail "Mermaid diagram uses styling" "$description" --kind pr "$fixtures/descriptions/pr-styled-mermaid.md"
expect fail "needs one Mermaid diagram" "$description" --kind pr "$fixtures/descriptions/pr-no-mermaid.md"
expect fail "template instructions were left in" "$description" --kind pr "$root/.github/pull_request_template.md"
expect fail "missing required section 'Endpoints'" "$description" --kind pr --require Endpoints "$fixtures/descriptions/pr-good.md"
expect pass "" "$description" --kind feature "$fixtures/descriptions/feature-good.md"
expect fail "must be written as Given/When/Then" "$description" --kind feature "$fixtures/descriptions/feature-no-gwt.md"

attribution="$scripts/check-ai-attribution.sh"
expect pass "" "$attribution" "$fixtures/messages/clean.txt"
expect fail "AI attribution found" "$attribution" "$fixtures/messages/trailer.txt"
expect fail "AI attribution found" "$attribution" "$fixtures/messages/phrase.txt"
expect fail "AI attribution found" "$attribution" "$fixtures/messages/robot.txt"

expect pass "" "$scripts/check-suppressions.sh" "$fixtures/suppressions/good"
expect fail "pragma suppression without a justification" "$scripts/check-suppressions.sh" "$fixtures/suppressions/bad"
expect pass "" "$scripts/check-suppressions.sh" "$fixtures/suppressions/generated"
expect fail "SuppressMessage without a Justification" "$scripts/check-suppressions.sh" "$fixtures/suppressions/bad"

expect pass "" "$scripts/check-env-ignored.sh" "$fixtures/env/good"
expect pass "" "$scripts/check-env-ignored.sh" "$root"
expect fail "does not ignore deploy/.env" "$scripts/check-env-ignored.sh" "$fixtures/env/missing"
expect fail "re-includes deploy/.env" "$scripts/check-env-ignored.sh" "$fixtures/env/reincluded"
expect fail "deploy/.env.example is missing" "$scripts/check-env-ignored.sh" "$fixtures/env/no-example"
expect pass "" "$scripts/check-codeowners.sh" "$fixtures/codeowners/good"
expect fail "no owner for '/tests/Modules/Sample/'" "$scripts/check-codeowners.sh" "$fixtures/codeowners/bad"

compose="$scripts/check-compose.py"
expect pass "" "$compose"
for mistake in \
  "worker: missing from production" \
  "mailpit: runs in production but not locally" \
  "postgres: no memory limit" \
  "postgres: runs postgres:17 but" \
  "api: no restart policy" \
  "api: no healthcheck" \
  "api: production runs published images" \
  "api: waits for other services" \
  "api: its root filesystem is writable" \
  "api: Persistence__ConnectionString is set locally and missing" \
  "api: DOTNET_ENVIRONMENT belongs to development"; do
  expect fail "$mistake" "$compose" "$root/deploy/compose.yaml" "$fixtures/compose/drifted.yaml"
done

scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT
printf 'namespace Sample;\n\ninternal static class Formatted\n{\n    public static void Run() { }\n}\n' > "$scratch/Formatted.cs"
mkdir "$scratch/bad"
printf 'namespace Sample;\ninternal   static class Unformatted {\npublic static void Run(){}\n}\n' > "$scratch/bad/Unformatted.cs"
expect pass "" dotnet csharpier check "$scratch/Formatted.cs"
expect fail "Was not formatted" dotnet csharpier check "$scratch/bad/Unformatted.cs"

# Which integration tests a change runs: two modules, where Kitchen reads the contracts of Orders.
graph="$scratch/graph"
fake_project() {
  local folder="$1"
  shift
  mkdir -p "$graph/$folder"
  for reference in "" "$@"; do
    [[ -n "$reference" ]] && printf '<ProjectReference Include="%s" />\n' "$graph/$reference/$(basename "$reference").csproj"
  done > "$graph/$folder/$(basename "$folder").csproj"
}
fake_project src/Platform/Frappe.Platform.Domain
fake_project src/Modules/Orders/Frappe.Orders.Contracts src/Platform/Frappe.Platform.Domain
fake_project src/Modules/Orders/Frappe.Orders.Infrastructure src/Modules/Orders/Frappe.Orders.Contracts
fake_project src/Modules/Kitchen/Frappe.Kitchen.Infrastructure src/Modules/Orders/Frappe.Orders.Contracts
fake_project tests/Modules/Orders/Frappe.Orders.IntegrationTests src/Modules/Orders/Frappe.Orders.Infrastructure
fake_project tests/Modules/Orders/Frappe.Orders.UnitTests src/Modules/Orders/Frappe.Orders.Infrastructure
fake_project tests/Modules/Kitchen/Frappe.Kitchen.IntegrationTests src/Modules/Kitchen/Frappe.Kitchen.Infrastructure
orders='{"name": "Frappe.Orders.IntegrationTests", "project": "tests/Modules/Orders/Frappe.Orders.IntegrationTests"}'
kitchen='{"name": "Frappe.Kitchen.IntegrationTests", "project": "tests/Modules/Kitchen/Frappe.Kitchen.IntegrationTests"}'
# affected <expected output> <changed path>...
affected() {
  local expected="$1"
  shift
  printf '%s\n' "$@" > "$scratch/changed.txt"
  expect_output "$expected" "$scripts/affected-tests.py" --root "$graph" --changed "$scratch/changed.txt"
}
affected "[$orders]" src/Modules/Orders/Frappe.Orders.Infrastructure/OrdersModule.cs
affected "[$kitchen]" src/Modules/Kitchen/Frappe.Kitchen.Infrastructure/KitchenModule.cs docs/README.md
affected "[$kitchen, $orders]" src/Modules/Orders/Frappe.Orders.Contracts/OrderPlacedV1.cs
affected "[]" docs/README.md README.md .github/labels.yml tests/Modules/Orders/Frappe.Orders.UnitTests/OrderTests.cs
affected "[$kitchen, $orders]" src/Platform/Frappe.Platform.Domain/Money.cs
affected "[$kitchen, $orders]" eng/Directory.Packages.props
affected "[$kitchen, $orders]" .github/workflows/ci.yml
affected "[$kitchen, $orders]" src/Modules/Menu/Frappe.Menu.Domain/Deleted.cs

printf 'src/Platform/Frappe.Platform.Domain/Money.cs\ndocs/README.md\n' > "$scratch/changed.txt"
expect_output '["Frappe.Platform.Domain"]' "$scripts/mutation.py" --list --changed "$scratch/changed.txt"
printf 'tests/Reference/Widgets/Frappe.Widgets.UnitTests/Widgets/WidgetTests.cs\n' > "$scratch/changed.txt"
expect_output '["Frappe.Widgets.Domain"]' "$scripts/mutation.py" --list --changed "$scratch/changed.txt"

quarantine="$scripts/check-quarantine.py"
expect pass "" "$quarantine" --root "$fixtures/quarantine" --issues "$fixtures/quarantine/open.json"
expect fail "issue 12 is closed" "$quarantine" --root "$fixtures/quarantine" --issues "$fixtures/quarantine/closed.json"
printf '{}' > "$scratch/issues.json"
expect fail "issue 12 is missing" "$quarantine" --root "$fixtures/quarantine" --issues "$scratch/issues.json"

expect pass "" "$scripts/within-budget.sh" 60 "A quick command" true
expect fail "" "$scripts/within-budget.sh" 60 "A failing command" false
expect pass "" bash -c '"$1" 0 "A slow command" sleep 1 | grep -q "::warning title=Over budget::A slow command"' _ "$scripts/within-budget.sh"

# Licenses: one package in a fake lock file, with the license each case declares.
licenses="$scratch/licenses"
# license_case <pass|fail> <expected fragment> <host|tests> <license element> <exceptions>
license_case() {
  local outcome="$1" fragment="$2" project="src/Hosts/Frappe.Api"
  [[ "$3" == "tests" ]] && project="tests/Frappe.ArchitectureTests"
  rm -rf "$licenses"
  mkdir -p "$licenses/$project" "$licenses/packages/sample/1.0.0"
  printf '{"dependencies": {"net11.0": {"Sample": {"type": "Transitive", "resolved": "1.0.0"}}}}' > "$licenses/$project/packages.lock.json"
  printf '<package><metadata>%s</metadata></package>' "$4" > "$licenses/packages/sample/1.0.0/sample.nuspec"
  printf '{"allowed": ["MIT", "Apache-2.0"], "exceptions": {%s}}' "$5" > "$licenses/policy.json"
  expect "$outcome" "$fragment" "$scripts/check-licenses.py" --root "$licenses" --packages "$licenses/packages" --policy "$licenses/policy.json"
}
spdx() { printf '<license type="expression">%s</license>' "$1"; }
never_ships='"sample": {"ships": false, "reason": "Only the tests use it."}'
license_case pass "" host "$(spdx MIT)" ""
license_case pass "" host "$(spdx 'GPL-3.0-only OR MIT')" ""
license_case fail "declares GPL-3.0-only" host "$(spdx GPL-3.0-only)" ""
license_case fail "declares MIT AND GPL-3.0-only" host "$(spdx 'MIT AND GPL-3.0-only')" ""
license_case fail "declares no SPDX license" host '<license type="file">LICENSE</license>' ""
license_case pass "" tests '<license type="file">LICENSE</license>' "$never_ships"
license_case fail "a host depends on it" host '<license type="file">LICENSE</license>' "$never_ships"
license_case fail "no longer needed" host "$(spdx MIT)" "$never_ships"

# The reference matrix: fake projects in a scratch repository that imports the real build files.
matrix="$scratch/matrix"
mkdir -p "$matrix"
printf '<Project><Import Project="%s/eng/Directory.Build.props" /></Project>\n' "$root" > "$matrix/Directory.Build.props"
printf '<Project><Import Project="%s/eng/Directory.Build.targets" /></Project>\n' "$root" > "$matrix/Directory.Build.targets"

# matrix_case <pass|fail> <expected fragment> <folder> <project name> [p:<project> | k:<package> | f:<framework>]...
matrix_case() {
  local outcome="$1" fragment="$2" folder="$3" name="$4"
  shift 4
  local project="$matrix/$folder/$name/$name.csproj"
  mkdir -p "$(dirname "$project")"
  {
    printf '<Project Sdk="Microsoft.NET.Sdk">\n  <ItemGroup>\n'
    for reference in "$@"; do
      case "$reference" in
        p:*) printf '    <ProjectReference Include="../%s/%s.csproj" />\n' "${reference#p:}" "${reference#p:}" ;;
        k:*) printf '    <PackageReference Include="%s" />\n' "${reference#k:}" ;;
        f:*) printf '    <FrameworkReference Include="%s" />\n' "${reference#f:}" ;;
      esac
    done
    printf '  </ItemGroup>\n</Project>\n'
  } > "$project"
  expect "$outcome" "$fragment" dotnet msbuild "$project" -nologo -t:FrappeEnforceReferenceMatrix
  rm -rf "$matrix/$folder"
}

sample="src/Modules/Sample"
matrix_case pass "" "$sample" Frappe.Sample.Domain p:Frappe.Platform.Domain p:Frappe.Platform.Primitives
matrix_case fail "FRAPPE0003" "$sample" Frappe.Sample.Domain k:Microsoft.EntityFrameworkCore
matrix_case fail "FRAPPE0003" "$sample" Frappe.Sample.Domain f:Microsoft.AspNetCore.App
matrix_case fail "may not reference project 'Frappe.Sample.Application'" "$sample" Frappe.Sample.Domain p:Frappe.Sample.Application
matrix_case pass "" "$sample" Frappe.Sample.Application p:Frappe.Sample.Domain p:Frappe.Sample.Contracts p:Frappe.Other.Contracts p:Frappe.Platform.Application.Abstractions
matrix_case fail "may not reference project 'Frappe.Other.Domain'" "$sample" Frappe.Sample.Application p:Frappe.Other.Domain
matrix_case fail "may not reference project 'Frappe.Sample.Infrastructure'" "$sample" Frappe.Sample.Application p:Frappe.Sample.Infrastructure
matrix_case fail "FRAPPE0003" "$sample" Frappe.Sample.Application k:Scrutor
matrix_case pass "" "$sample" Frappe.Sample.Infrastructure p:Frappe.Sample.Application p:Frappe.Sample.Domain k:Npgsql.EntityFrameworkCore.PostgreSQL
matrix_case fail "may not reference project 'Frappe.Sample.Presentation'" "$sample" Frappe.Sample.Infrastructure p:Frappe.Sample.Presentation
matrix_case pass "" "$sample" Frappe.Sample.Presentation p:Frappe.Sample.Application p:Frappe.Sample.Domain p:Frappe.Other.Contracts f:Microsoft.AspNetCore.App
matrix_case fail "may not reference project 'Frappe.Sample.Infrastructure'" "$sample" Frappe.Sample.Presentation p:Frappe.Sample.Infrastructure
matrix_case fail "FRAPPE0004" "$sample" Frappe.Sample.Presentation k:Microsoft.EntityFrameworkCore
matrix_case pass "" "$sample" Frappe.Sample.Contracts p:Frappe.Platform.Contracts p:Frappe.Platform.Primitives
matrix_case fail "may not reference project 'Frappe.Sample.Domain'" "$sample" Frappe.Sample.Contracts p:Frappe.Sample.Domain
matrix_case fail "may not reference project 'Frappe.Other.Contracts'" "$sample" Frappe.Sample.Contracts p:Frappe.Other.Contracts
matrix_case fail "may not reference project 'Frappe.Sample.Infrastructure'" "tests/Reference/Sample" Frappe.Sample.Application p:Frappe.Sample.Infrastructure
matrix_case fail "may not reference project 'Frappe.Platform.Domain'" "src/Platform" Frappe.Platform.Primitives p:Frappe.Platform.Domain
matrix_case fail "FRAPPE0003" "src/Platform" Frappe.Platform.Application.Abstractions k:Scrutor
matrix_case pass "" "tests/Modules/Sample" Frappe.Sample.UnitTests p:Frappe.Sample.Infrastructure k:NSubstitute
matrix_case fail "may not reference project 'Frappe.Platform.Triggers'" "$sample" Frappe.Sample.Application p:Frappe.Platform.Triggers
matrix_case fail "may not reference project 'Frappe.Platform.Http'" "$sample" Frappe.Sample.Domain p:Frappe.Platform.Http
matrix_case pass "" "$sample" Frappe.Sample.Presentation p:Frappe.Sample.Application p:Frappe.Platform.Http
matrix_case fail "may not reference project 'Frappe.Platform.Persistence'" "$sample" Frappe.Sample.Presentation p:Frappe.Platform.Persistence
matrix_case pass "" "$sample" Frappe.Sample.Presentation p:Frappe.Sample.Application p:Frappe.Platform.Messaging
matrix_case fail "may not reference project 'Frappe.Platform.Messaging.Nats'" "$sample" Frappe.Sample.Presentation p:Frappe.Platform.Messaging.Nats
matrix_case fail "may not reference project 'Frappe.Platform.Messaging'" "$sample" Frappe.Sample.Application p:Frappe.Platform.Messaging
matrix_case fail "may not reference project 'Frappe.Platform.Messaging'" "$sample" Frappe.Sample.Domain p:Frappe.Platform.Messaging
matrix_case fail "FRAPPE0003" "$sample" Frappe.Sample.Application k:NATS.Net

# The in-house analyzers: a scratch module with one violation per rule must fail the build with every id.
analyzers="$matrix/$sample/Frappe.Sample.Application"
mkdir -p "$analyzers"
cp "$fixtures/analyzers/Violations.cs" "$analyzers/"
cat > "$analyzers/Frappe.Sample.Application.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <RestorePackagesWithLockFile>false</RestorePackagesWithLockFile>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$root/src/Platform/Frappe.Platform.Application.Abstractions/Frappe.Platform.Application.Abstractions.csproj" />
  </ItemGroup>
</Project>
XML
dotnet build "$analyzers" -nologo > "$scratch/analyzers.log" 2>&1
for id in FRAPPE1001 FRAPPE1002 FRAPPE1003 FRAPPE1004 FRAPPE1005 FRAPPE1006; do
  expect pass "" grep -q "error $id" "$scratch/analyzers.log"
done

subscribers="$matrix/$sample/Frappe.Sample.Presentation"
mkdir -p "$subscribers"
cp "$fixtures/analyzers/SubscriberViolations.cs" "$subscribers/"
cat > "$subscribers/Frappe.Sample.Presentation.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <RestorePackagesWithLockFile>false</RestorePackagesWithLockFile>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$root/src/Platform/Frappe.Platform.Messaging/Frappe.Platform.Messaging.csproj" />
  </ItemGroup>
</Project>
XML
dotnet build "$subscribers" -nologo > "$scratch/subscribers.log" 2>&1
expect pass "" grep -q "error FRAPPE1007" "$scratch/subscribers.log"
rm -rf "$matrix/$sample"

if [[ "${1:-}" == "--with-network" ]]; then
  commitlint=("$scripts/commitlint.sh")
  expect pass "" "${commitlint[@]}" --message-file "$fixtures/messages/commit-good.txt"
  expect pass "" "${commitlint[@]}" --message-file "$fixtures/messages/commit-breaking.txt"
  expect fail "type-empty" "${commitlint[@]}" --message-file "$fixtures/messages/commit-no-type.txt"
  expect fail "scope-enum" "${commitlint[@]}" --message-file "$fixtures/messages/commit-unknown-scope.txt"

  # The contracts: what only adds passes and is described; what breaks somebody fails, unless it was approved.
  contracts="$scripts/contract-changes.py" versions="$fixtures/contracts"
  expect pass "" "$contracts" "$versions/base" "$versions/base" --digest "$scratch/same.md"
  expect pass "" test ! -s "$scratch/same.md"
  expect pass "" "$contracts" "$versions/base" "$versions/additive" --digest "$scratch/digest.md" --sections "$scratch/sections.txt"
  expect_output $'Endpoints\nEvents\nMetrics' cat "$scratch/sections.txt"
  expect pass "" grep -q "GET /v1/samples/count: endpoint added" "$scratch/digest.md"
  expect pass "" grep -q "new frappe.samples.sample.returned" "$scratch/digest.md"
  for broken in \
    "removed the required property \`name\` from the response" \
    "frappe.samples.sample.sold.v1.id: the property was removed" \
    "samples.sample.view: the permission was removed" \
    "frappe.samples._internal.sample.requested: the subject was removed"; do
    expect fail "$broken" "$contracts" "$versions/base" "$versions/breaking"
  done
  expect pass "" "$contracts" "$versions/base" "$versions/breaking" --approved

  # The SQL of migrations, and which migrations a branch adds to the base.
  migrations="$scripts/check-migrations.sh"
  expect pass "" "$migrations" --sql "$fixtures/migrations/good.sql"
  expect pass "" "$migrations" --sql "$fixtures/migrations/concurrent.sql"
  expect fail "ban-drop-column" "$migrations" --sql "$fixtures/migrations/drop.sql"
  expect fail "renaming-column" "$migrations" --sql "$fixtures/migrations/rename.sql"
  expect fail "adding-required-field" "$migrations" --sql "$fixtures/migrations/required.sql"
  expect fail "require-concurrent-index-creation" "$migrations" --sql "$fixtures/migrations/lock.sql"
  folder="tests/Reference/Widgets/Frappe.Widgets.Infrastructure/Persistence/Migrations"
  base="$scratch/base/$folder"

  # The base has the migrations of every module, as main does: one that was merged may drop what the owner approved, and
  # is not looked at again.
  while IFS= read -r merged; do
    mkdir -p "$scratch/base/$merged"
    cp "$root/$merged"/*.cs "$scratch/base/$merged/"
  done < <(cd "$root" && find src/Modules tests/Reference -type d -path '*/Persistence/Migrations' -not -path '*/obj/*')
  expect pass "" "$migrations" "$scratch/base"
  newest="$(find "$base" -name '[0-9]*_*.Designer.cs' -printf '%f\n' | sort | tail -n 1)"
  rm "$base/${newest%.Designer.cs}".*
  expect pass "" "$migrations" "$scratch/base"
  touch "$base/20260101000000_Gone.cs"
  expect fail "never renamed or deleted: 20260101000000_Gone" "$migrations" "$scratch/base"
  rm "$base/20260101000000_Gone.cs" "$base"/*_Initial.*
  expect fail "is older than" "$migrations" "$scratch/base"

  # A token that exists nowhere: written into a file of this repository, it would be a finding itself.
  mkdir "$scratch/clean" "$scratch/leak"
  echo "nothing to see" > "$scratch/clean/settings.txt"
  printf 'token = "ghp_%s"\n' "$(head -c 400 /dev/urandom | base64 | tr -dc 'a-zA-Z0-9' | head -c 36)" > "$scratch/leak/settings.txt"
  expect pass "" "$scripts/check-secrets.sh" "$scratch/clean"
  expect fail "github-pat" "$scripts/check-secrets.sh" "$scratch/leak"

  expect fail "runs as root" "$scripts/check-images.sh" nats:2.15.3-alpine
  expect fail "is below its minimum mutation score" "$scripts/mutation.py" --project Frappe.Platform.Primitives --minimum 100

  # A package with a published vulnerability does not even restore.
  vulnerable="$matrix/Vulnerable"
  mkdir -p "$vulnerable"
  cat > "$vulnerable/Vulnerable.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>
    <RestorePackagesWithLockFile>false</RestorePackagesWithLockFile>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Newtonsoft.Json" Version="12.0.1" />
  </ItemGroup>
</Project>
XML
  expect fail "NU1903" dotnet restore "$vulnerable"
fi

if [[ "$failures" -gt 0 ]]; then
  echo "$failures check test(s) failed."
  exit 1
fi

echo "All check tests passed."
