#!/usr/bin/env python3
"""Runs Stryker.NET on the Platform and Domain projects and fails when a score is below its minimum.

Usage: mutation.py --all | --changed <file with one repository path per line> | --project <name>
       [--list]           prints what would run, as a JSON list, and runs nothing
       [--minimum <0-100>]  replaces the minimum of every project

eng/mutation-scores.json holds the minimums. A minimum is only ever raised. eng/stryker-config.json leaves out the texts
of errors, which are not rules: names on the wire are held by the contract snapshots.
"""

import argparse
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SCORES = ROOT / "eng" / "mutation-scores.json"
CONFIG = ROOT / "eng" / "stryker-config.json"


def targets() -> dict[str, dict]:
    """Every mutated project: where it lives, the unit tests that must notice, and its minimum score."""
    scores = json.loads(SCORES.read_text())
    found = {}
    for tests in sorted((ROOT / "tests" / "Platform").glob("*.Tests")):
        name = tests.name.removesuffix(".Tests")
        source = ROOT / "src" / "Platform" / name
        if source.is_dir():
            found[name] = {"source": source, "tests": tests}
    for tests in sorted((ROOT / "tests").glob("*/*/*.UnitTests")):
        module = tests.name.removesuffix(".UnitTests")
        shipped = ROOT / "src" / "Modules" / tests.parent.name / f"{module}.Domain"
        source = shipped if shipped.is_dir() else tests.parent / f"{module}.Domain"
        if source.is_dir():
            found[source.name] = {"source": source, "tests": tests}
    for name, target in found.items():
        target["minimum"] = scores["projects"].get(name, scores["default"])
    if unknown := set(scores["projects"]) - set(found):
        sys.exit(f"error: {SCORES.name} names projects that are not mutated: {', '.join(sorted(unknown))}.")
    return found


def touched(known: dict[str, dict], changed: list[str]) -> list[str]:
    """The projects whose code or unit tests changed. The whole project runs: a score over a few lines says little."""
    if any(path.startswith("eng/") and ("mutation" in path or "stryker" in path) for path in changed):
        return list(known)
    return [
        name
        for name, target in known.items()
        if any(path.startswith(f"{target[side].relative_to(ROOT).as_posix()}/") for path in changed for side in ("source", "tests"))
    ]


def run(name: str, target: dict) -> bool:
    output = ROOT / "artifacts" / "mutation" / name
    command = ["dotnet", "stryker", "--project", f"{name}.csproj", "--test-runner", "mtp", "--config-file", str(CONFIG), "--output", str(output)]
    command += ["--reporter", "json", "--reporter", "html", "--reporter", "cleartext"]
    command += ["--threshold-high", "100", "--threshold-low", str(target["minimum"]), "--break-at", str(target["minimum"])]
    print(f"{name}: minimum {target['minimum']} %", flush=True)
    if subprocess.run(command, cwd=target["tests"], check=False).returncode == 0:
        return True
    print(f"error: {name} is below its minimum mutation score, or Stryker could not run.", file=sys.stderr)
    return False


def main() -> None:
    parser = argparse.ArgumentParser()
    scope = parser.add_mutually_exclusive_group(required=True)
    scope.add_argument("--all", action="store_true")
    scope.add_argument("--changed", type=Path)
    scope.add_argument("--project")
    parser.add_argument("--list", action="store_true")
    parser.add_argument("--minimum", type=int)
    arguments = parser.parse_args()

    known = targets()
    if arguments.minimum is not None:
        for target in known.values():
            target["minimum"] = arguments.minimum
    if arguments.project:
        if arguments.project not in known:
            sys.exit(f"error: '{arguments.project}' is not a mutated project: {', '.join(known)}.")
        plan = [arguments.project]
    elif arguments.changed:
        plan = touched(known, arguments.changed.read_text().splitlines())
    else:
        plan = list(known)

    if arguments.list:
        print(json.dumps(plan))
        return
    if not plan:
        print("Mutation check passed: no Platform or Domain code changed.")
        return
    results = [run(name, known[name]) for name in plan]
    if not all(results):
        sys.exit(1)
    print("Mutation check passed.")


if __name__ == "__main__":
    main()
