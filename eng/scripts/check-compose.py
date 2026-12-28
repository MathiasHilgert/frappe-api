#!/usr/bin/env python3
"""Fails when the production Compose file drifts from the local one or loses what production needs.

Compose itself reads both files, with no variable replaced, so no secret is ever resolved or printed.
Usage: check-compose.py [local file] [production file]
"""

import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
# The stores of production are somebody else's, so the local one is a tool too.
DEVELOPMENT_TOOLS = {"mailpit", "otel-lgtm", "pictures", "public-bucket", "seaweedfs"}
HOSTS = {"migrator", "api", "worker", "jobs"}
# What only a local host is told.
LOCAL_SETTINGS = {"DOTNET_ENVIRONMENT", "ASPNETCORE_ENVIRONMENT", "Notifications__Email__Endpoint"}


def read(path: Path) -> dict:
    command = ["docker", "compose", "--file", str(path), "--profile", "*", "config", "--no-interpolate", "--format", "json"]
    result = subprocess.run(command, capture_output=True, text=True, check=False)
    if result.returncode != 0:
        sys.exit(f"error: {path} is not a valid Compose file: {result.stderr.strip()}")
    return json.loads(result.stdout)["services"]


def check(local: dict, production: dict) -> list[str]:
    problems = []
    expected = set(local) - DEVELOPMENT_TOOLS
    problems += [f"{name}: missing from production" for name in sorted(expected - set(production))]
    problems += [f"{name}: runs in production but not locally, or is a development tool" for name in sorted(set(production) - expected)]

    for name in sorted(expected & set(production)):
        here, there = local[name], production[name]
        limits = there.get("deploy", {}).get("resources", {}).get("limits", {})
        problems += [f"{name}: no {limit} limit" for limit in ("cpus", "memory") if not limits.get(limit)]
        if not there.get("restart"):
            problems.append(f"{name}: no restart policy")
        if name != "migrator" and not there.get("healthcheck"):
            problems.append(f"{name}: no healthcheck")
        if there.get("build"):
            problems.append(f"{name}: production runs published images and builds nothing")

        waits = {k: v["condition"] for k, v in here.get("depends_on", {}).items() if k not in DEVELOPMENT_TOOLS}
        if waits != {k: v["condition"] for k, v in there.get("depends_on", {}).items()}:
            problems.append(f"{name}: waits for other services than locally")

        if name not in HOSTS:
            if here["image"] != there["image"]:
                problems.append(f"{name}: runs {there['image']} but {here['image']} locally")
            continue

        if not there.get("read_only"):
            problems.append(f"{name}: its root filesystem is writable")
        settings = set(there.get("environment", {}))
        problems += [f"{name}: {key} is set locally and missing" for key in sorted(set(here["environment"]) - LOCAL_SETTINGS - settings)]
        problems += [f"{name}: {key} belongs to development" for key in sorted(settings & LOCAL_SETTINGS)]

    return problems


def main() -> int:
    local = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "deploy" / "compose.yaml"
    production = Path(sys.argv[2]) if len(sys.argv) > 2 else ROOT / "deploy" / "compose.prod.yaml"
    problems = check(read(local), read(production))
    for problem in problems:
        print(f"error: {production.name}: {problem}.", file=sys.stderr)
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
