#!/usr/bin/env python3
"""Fails when a locked package, direct or transitive, has a license outside the allowlist of eng/licenses.json.

Usage: check-licenses.py [--root <folder>] [--packages <NuGet packages folder>] [--policy <file>]

It reads what the packages themselves declare, so the solution must be restored first. A package that declares no SPDX
expression needs an exception with a reason; an exception marked as never shipped fails when the hosts reach it.
"""

import argparse
import json
import os
import re
import sys
from pathlib import Path

EXPRESSION = re.compile(r'<license\s+type="expression"[^>]*>([^<]+)</license>')
OPERATORS = re.compile(r"\(|\)|\s+(?:AND|OR|WITH)\s+")


def locked(root: Path) -> dict[tuple[str, str], bool]:
    """Every locked package and version, and whether a host depends on it."""
    found: dict[tuple[str, str], bool] = {}
    for base in ("src", "tests"):
        for lock in (root / base).rglob("packages.lock.json"):
            if "bin" in lock.parts or "obj" in lock.parts:
                continue
            hosts = lock.relative_to(root).as_posix().startswith("src/Hosts/")
            for framework in json.loads(lock.read_text(encoding="utf-8-sig"))["dependencies"].values():
                for name, package in framework.items():
                    if package["type"] != "Project":
                        key = (name.lower(), package["resolved"].lower())
                        found[key] = found.get(key, False) or hosts
    return found


def accepted(expression: str, allowed: set[str]) -> bool:
    """An OR needs one accepted side; everything else needs all of them."""
    if " OR " in expression and "(" not in expression:
        return any(accepted(side, allowed) for side in expression.split(" OR "))
    return all(part.strip() in allowed for part in OPERATORS.split(expression) if part.strip())


def main() -> None:
    root = Path(__file__).resolve().parents[2]
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", type=Path, default=root)
    parser.add_argument("--packages", type=Path, default=Path(os.environ.get("NUGET_PACKAGES", Path.home() / ".nuget/packages")))
    parser.add_argument("--policy", type=Path, default=root / "eng" / "licenses.json")
    arguments = parser.parse_args()

    policy = json.loads(arguments.policy.read_text())
    allowed = set(policy["allowed"])
    exceptions = {name.lower(): exception for name, exception in policy["exceptions"].items()}
    problems, used = [], set()
    packages = locked(arguments.root)
    for (name, version), shipped in sorted(packages.items()):
        nuspec = arguments.packages / name / version / f"{name}.nuspec"
        if not nuspec.exists():
            problems.append(f"{name} {version}: is not restored, so its license cannot be read.")
            continue
        declared = EXPRESSION.search(nuspec.read_text(encoding="utf-8-sig"))
        if declared and accepted(declared.group(1), allowed):
            continue
        license_name = declared.group(1) if declared else "no SPDX license"
        exception = exceptions.get(name)
        if exception is None:
            problems.append(f"{name} {version}: declares {license_name}, which is not allowed.")
            continue
        used.add(name)
        if shipped and not exception["ships"]:
            problems.append(f"{name} {version}: its exception says it never ships, and a host depends on it.")
    problems += [f"{name}: its exception is no longer needed; delete it." for name in sorted(set(exceptions) - used)]

    for problem in problems:
        print(f"error: {problem}", file=sys.stderr)
    if problems:
        sys.exit(1)
    print(f"License check passed: {len(packages)} packages.")


if __name__ == "__main__":
    main()
