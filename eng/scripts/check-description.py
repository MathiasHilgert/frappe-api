#!/usr/bin/env python3
"""Checks a pull request or issue description against the repository's description rules.

Usage: check-description.py --kind <kind> [--require <section>]... <file>

Fails when a required section is missing, a section is empty, a placeholder (N/A, TBD, None)
appears as content, template instructions are left in, or a Mermaid block uses styling.
"""

import argparse
import re
import sys
from pathlib import Path

REQUIRED_SECTIONS = {
    "pr": ["TL;DR", "The story", "What changed", "How to review"],
    "bug": ["What happened", "Steps to reproduce", "Expected behaviour"],
    "feature": ["Problem", "Proposal", "Acceptance criteria"],
    "tech-debt": ["Problem", "Impact", "Proposal"],
    "spike": ["Question", "Timebox", "Expected output"],
    "decision": ["Context", "Options", "Proposal"],
    "incident": ["What happened", "Root cause", "Follow-up actions"],
}

PLACEHOLDERS = {"n/a", "na", "tbd", "none", "todo"}
HEADING = re.compile(r"^(#{1,6})\s+(.*?)\s*#*\s*$")
FENCE = re.compile(r"^\s*(```|~~~)\s*([A-Za-z0-9_-]*)")
MERMAID_STYLING = re.compile(
    r"^\s*(style|classDef|linkStyle|class)\s|%%\{|:::|\b(fill|stroke|color)\s*:", re.IGNORECASE
)
GIVEN_WHEN_THEN = [re.compile(rf"\b{word}\b", re.IGNORECASE) for word in ("given", "when", "then")]


def is_emoji(character: str) -> bool:
    code = ord(character)
    return code >= 0x1F000 or 0x2600 <= code <= 0x27BF


def parse(lines: list[str]) -> tuple[list[dict], list[str]]:
    """Returns the sections of the document and the errors found while reading it."""
    sections: list[dict] = []
    errors: list[str] = []
    current = None
    fence = None
    language = ""

    for number, line in enumerate(lines, start=1):
        fence_match = FENCE.match(line)
        if fence is None and fence_match:
            fence, language = fence_match.group(1), fence_match.group(2).lower()
            if current is not None:
                current["content"].append(line)
                if language == "mermaid":
                    current["mermaid"] = True
            continue

        if fence is not None:
            if line.strip().startswith(fence):
                fence = None
            elif language == "mermaid":
                if MERMAID_STYLING.search(line) or any(is_emoji(c) for c in line):
                    errors.append(f"line {number}: Mermaid diagram uses styling or emojis.")
            if current is not None:
                current["content"].append(line)
            continue

        if "<!--" in line or "-->" in line:
            errors.append(f"line {number}: template instructions were left in.")
            continue

        heading = HEADING.match(line)
        if heading:
            current = {
                "level": len(heading.group(1)),
                "title": heading.group(2).strip(),
                "line": number,
                "content": [],
                "mermaid": False,
            }
            sections.append(current)
            continue

        if current is not None and line.strip():
            current["content"].append(line)
            token = re.sub(r"^[\s>*+\-\d.]*|[\s.:!]*$", "", line).lower()
            if token in PLACEHOLDERS:
                errors.append(
                    f"line {number}: section '{current['title']}' contains the placeholder "
                    f"'{line.strip()}'. Delete a section that does not apply."
                )

    return sections, errors


def check(kind: str, extra_required: list[str], text: str) -> list[str]:
    sections, errors = parse(text.splitlines())

    for index, section in enumerate(sections):
        following = sections[index + 1] if index + 1 < len(sections) else None
        has_children = following is not None and following["level"] > section["level"]
        if not section["content"] and not has_children:
            errors.append(f"line {section['line']}: section '{section['title']}' is empty.")

    by_title = {section["title"].lower(): section for section in sections}
    for title in REQUIRED_SECTIONS[kind] + extra_required:
        if title.lower() not in by_title:
            errors.append(f"missing required section '{title}'.")

    if kind == "pr" and "what changed" in by_title and not by_title["what changed"]["mermaid"]:
        errors.append("section 'What changed' needs one Mermaid diagram.")

    if kind == "feature" and "acceptance criteria" in by_title:
        criteria = "\n".join(by_title["acceptance criteria"]["content"])
        if criteria and not all(pattern.search(criteria) for pattern in GIVEN_WHEN_THEN):
            errors.append("section 'Acceptance criteria' must be written as Given/When/Then.")

    return errors


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--kind", required=True, choices=sorted(REQUIRED_SECTIONS))
    parser.add_argument("--require", action="append", default=[], metavar="SECTION")
    parser.add_argument("file", type=Path)
    arguments = parser.parse_args()

    errors = check(arguments.kind, arguments.require, arguments.file.read_text(encoding="utf-8"))
    for error in errors:
        print(f"error: {arguments.file}: {error}", file=sys.stderr)

    if not errors:
        print("Description check passed.")

    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
