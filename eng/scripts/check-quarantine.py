#!/usr/bin/env python3
"""Fails when a quarantined test names an issue that is not open.

Usage: check-quarantine.py [--issues <file with {"<number>": "<state>"}>] [--root <folder>]

Without --issues the states are read from GitHub, for the repository in GITHUB_REPOSITORY, with GH_TOKEN.
"""

import argparse
import json
import os
import re
import sys
import urllib.error
import urllib.request
from pathlib import Path

MARK = re.compile(r"^\s*\[[^\]]*\bQuarantine\((?:issue:\s*)?(\d+)\)", re.MULTILINE)


def quarantined(root: Path) -> dict[str, list[str]]:
    """The files that quarantine something, by issue number."""
    found: dict[str, list[str]] = {}
    for file in sorted((root / "tests").rglob("*.cs")):
        if "obj" not in file.parts and "bin" not in file.parts:
            for issue in MARK.findall(file.read_text(encoding="utf-8-sig")):
                found.setdefault(issue, []).append(file.relative_to(root).as_posix())
    return found


def state_on_github(issue: str) -> str:
    request = urllib.request.Request(
        f"https://api.github.com/repos/{os.environ['GITHUB_REPOSITORY']}/issues/{issue}",
        headers={"Accept": "application/vnd.github+json", "Authorization": f"Bearer {os.environ['GH_TOKEN']}"},
    )
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            found = json.load(response)
    except urllib.error.HTTPError as error:
        if error.code in (404, 410):
            return "missing"
        raise
    return "a pull request" if "pull_request" in found else found["state"]


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--issues", type=Path)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[2])
    arguments = parser.parse_args()
    known = json.loads(arguments.issues.read_text()) if arguments.issues else None

    failed = False
    found = quarantined(arguments.root)
    for issue, files in found.items():
        state = state_on_github(issue) if known is None else known.get(issue, "missing")
        if state != "open":
            failed = True
            print(f"error: issue {issue} is {state}, not open; it quarantines a test in {', '.join(files)}.", file=sys.stderr)
    if failed:
        sys.exit("error: fix the test and remove [Quarantine], or open an issue that tracks it.")
    print(f"Quarantine check passed: {sum(map(len, found.values()))} quarantined test(s) or class(es).")


if __name__ == "__main__":
    main()
