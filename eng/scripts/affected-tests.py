#!/usr/bin/env python3
"""Prints, as a JSON list, the integration test projects a change can break.

Usage: affected-tests.py --all
       affected-tests.py --changed <file with one repository path per line> [--root <folder>]

A file belongs to the project whose folder holds it, and a project is affected when it, or anything it references, has
a change. A change of the platform, the hosts, eng/ or the build runs everything, and so does any path this script
does not recognize: it never guesses that a change is harmless.
"""

import argparse
import json
import re
import sys
from pathlib import Path, PurePosixPath

REFERENCE = re.compile(r'<ProjectReference\s[^>]*Include="([^"]+)"')
SUFFIX = ".IntegrationTests"
# What every module stands on.
EVERYTHING = ("src/Platform/", "src/Hosts/", "tests/Platform/Frappe.Platform.Testing/", "eng/")
# What no test reads while it runs. The architecture tests check the documentation, and always run in full.
NOTHING = re.compile(r"^(docs/.*|[^/]+\.md|\.github/(?!workflows/|actions/).*)$")


def projects(root: Path) -> dict[str, set[str]]:
    """Every project folder, with the folders it references."""
    graph = {}
    for base in ("src", "tests"):
        for project in (root / base).rglob("*.csproj"):
            references = (
                (project.parent / include.replace("\\", "/")).resolve().parent
                for include in REFERENCE.findall(project.read_text(encoding="utf-8-sig"))
            )
            folder = project.parent.relative_to(root).as_posix()
            graph[folder] = {reference.relative_to(root).as_posix() for reference in references}
    return graph


def affected(graph: dict[str, set[str]], changed: list[str]) -> set[str]:
    everything = set(graph)
    hit: set[str] = set()
    for path in changed:
        if NOTHING.match(path):
            continue
        owner = next((str(folder) for folder in PurePosixPath(path).parents if str(folder) in graph), None)
        if owner is None or path.startswith(EVERYTHING):
            return everything
        hit.add(owner)

    while dependents := {folder for folder, references in graph.items() if folder not in hit and references & hit}:
        hit |= dependents
    return hit


def main() -> None:
    parser = argparse.ArgumentParser()
    scope = parser.add_mutually_exclusive_group(required=True)
    scope.add_argument("--all", action="store_true")
    scope.add_argument("--changed", type=Path)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[2])
    arguments = parser.parse_args()

    graph = projects(arguments.root.resolve())
    if arguments.all:
        hit = set(graph)
    else:
        hit = affected(graph, [line for line in arguments.changed.read_text().splitlines() if line])
    tests = sorted(folder for folder in hit if folder.endswith(SUFFIX))
    json.dump([{"name": Path(test).name, "project": test} for test in tests], sys.stdout)
    print()


if __name__ == "__main__":
    main()
