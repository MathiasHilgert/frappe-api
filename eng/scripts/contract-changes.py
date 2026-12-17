#!/usr/bin/env python3
"""Compares the committed contracts of two checkouts: fails on a breaking change and writes the contract digest.

Usage: contract-changes.py <base checkout> <head checkout> [--approved] [--digest <file>] [--sections <file>]

The contracts are the snapshots the tests keep equal to the code: the OpenAPI documents, the message schemas, the
subjects, the permissions and the metrics. With --approved a breaking change is reported and does not fail.
--digest receives the changes as Markdown, and nothing when there is none; --sections receives one line per section
the pull request description must then have.
"""

import argparse
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CLI = "tests/Tools/Frappe.Cli.IntegrationTests/Snapshots/"
MESSAGES = CLI + "messages.verified.json"
# Names others hold on to: a role stores a permission, a queue stores a subject.
NAMES = {"permission": CLI + "permissions.verified.txt", "subject": CLI + "subjects.verified.txt"}
METRICS = CLI + "metrics.verified.txt"
WARNING = 2
# renovate: datasource=docker depName=tufin/oasdiff
OASDIFF_VERSION = "v1.45.0"


def lines(checkout: Path, path: str) -> list[str]:
    file = checkout / path
    return file.read_text(encoding="utf-8-sig").split("\n") if file.exists() else []


def added_and_removed(base: Path, head: Path, path: str) -> tuple[list[str], list[str]]:
    before, after = ({line for line in lines(side, path) if line.strip()} for side in (base, head))
    return sorted(after - before), sorted(before - after)


def documents(checkout: Path) -> set[str]:
    return {
        file.relative_to(checkout).as_posix()
        for file in (checkout / "tests").glob("**/Snapshots/openapi.*.verified.json")
        if "bin" not in file.parts
    }


def http(base: Path, head: Path) -> tuple[list[str], list[str]]:
    """Every change of the HTTP API, and the ones that break a client. oasdiff decides which is which."""
    changes, breaking = [], []
    before, after = documents(base), documents(head)
    for path in sorted(before - after):
        breaking.append(f"{Path(path).name}: the whole document was removed.")
    for path in sorted(before & after):
        command = ["docker", "run", "--rm", "--network", "none"]
        command += ["--volume", f"{base}:/base:ro", "--volume", f"{head}:/head:ro"]
        command += [f"tufin/oasdiff:{OASDIFF_VERSION}", "changelog", f"/base/{path}", f"/head/{path}", "--format", "json"]
        result = subprocess.run(command, capture_output=True, text=True, check=False)
        if result.returncode != 0:
            sys.exit(f"error: oasdiff could not compare {path}: {result.stderr.strip()}")
        for change in json.loads(result.stdout or "[]") or []:
            where = " ".join(part for part in (change.get("operation"), change.get("path")) if part)
            text = f"{where}: {change['text']}" if where else change["text"]
            changes.append(text)
            if change["level"] >= WARNING:
                breaking.append(text)
    return changes + [text for text in breaking if text not in changes], breaking


def messages(base: Path, head: Path) -> tuple[list[str], list[str]]:
    before, after = (json.loads("\n".join(lines(side, MESSAGES)) or "{}") for side in (base, head))
    changes = [f"{subject}: new {after[subject]['kind']}" for subject in sorted(set(after) - set(before))]
    changes += [f"{subject}: removed" for subject in sorted(set(before) - set(after))]
    changes += [f"{subject}: the schema changed" for subject in sorted(set(before) & set(after)) if before[subject] != after[subject]]
    if not changes or not before:
        return changes, []
    if not after:
        return changes, ["every message was removed."]

    command = ["dotnet", "run", "--project", str(ROOT / "src/Tools/Frappe.Cli"), "--", "contracts", "compare"]
    result = subprocess.run([*command, str(base / MESSAGES), str(head / MESSAGES)], capture_output=True, text=True, check=False)
    breaking = [line for line in result.stderr.splitlines() if line.startswith("frappe.")]
    if result.returncode != 0 and not breaking:
        sys.exit(f"error: the messages could not be compared: {result.stdout}{result.stderr}")
    return changes, breaking


def names(base: Path, head: Path) -> tuple[list[str], list[str]]:
    changes, breaking = [], []
    for kind, path in NAMES.items():
        added, removed = added_and_removed(base, head, path)
        changes += [f"new {kind} {name}" for name in added]
        breaking += [f"{name}: the {kind} was removed." for name in removed]
    return changes, breaking


def metrics(base: Path, head: Path) -> list[str]:
    added, removed = added_and_removed(base, head, METRICS)
    return [f"new {name}" for name in added] + [f"removed {name}" for name in removed]


def digest(sections: dict[str, list[str]], breaking: list[str]) -> str:
    if not breaking and not any(sections.values()):
        return ""
    text = ["## Contract digest", "", "What this pull request changes for clients, other modules and dashboards."]
    if breaking:
        text += ["", "### Breaking", "", *(f"- {change}" for change in breaking)]
    for title, changes in sections.items():
        if changes:
            text += ["", f"### {title}", "", *(f"- {change}" for change in changes)]
    return "\n".join(text) + "\n"


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("base", type=Path)
    parser.add_argument("head", type=Path)
    parser.add_argument("--approved", action="store_true")
    parser.add_argument("--digest", type=Path)
    parser.add_argument("--sections", type=Path)
    arguments = parser.parse_args()
    base, head = arguments.base.resolve(), arguments.head.resolve()

    endpoints, broken_endpoints = http(base, head)
    events, broken_events = messages(base, head)
    others, broken_names = names(base, head)
    required = {"Endpoints": endpoints, "Events": events, "Metrics": metrics(base, head)}
    breaking = broken_endpoints + broken_events + broken_names

    if arguments.digest:
        arguments.digest.write_text(digest({**required, "Names": others}, breaking))
    if arguments.sections:
        arguments.sections.write_text("".join(f"{title}\n" for title, changes in required.items() if changes))

    for change in breaking:
        print(f"breaking: {change}", file=sys.stderr)
    if breaking and not arguments.approved:
        sys.exit(
            "error: publish a new version beside the old one, or ask the owner for the `status: breaking-approved` label "
            "(docs/guides/pull-requests.md)."
        )
    print(f"Contract check passed: {len(breaking)} approved breaking change(s).")


if __name__ == "__main__":
    main()
