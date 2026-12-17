#!/usr/bin/env python3
"""Asks the running Compose environment what a client and an operator would ask first.

Usage: smoke-test.py [--address http://localhost:8080] [--compose-file deploy/compose.yaml]
"""

import argparse
import json
import subprocess
import sys
import urllib.error
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RUNTIME = {"api", "worker", "jobs"}


def get(address: str) -> tuple[int, dict[str, str], str]:
    try:
        with urllib.request.urlopen(address, timeout=10) as response:
            return response.status, {key.lower(): value for key, value in response.headers.items()}, response.read().decode()
    except urllib.error.HTTPError as error:
        return error.code, {key.lower(): value for key, value in error.headers.items()}, error.read().decode()
    except OSError as error:
        return 0, {}, str(error)


def api(address: str) -> list[str]:
    problems = []
    for path in ("/health/live", "/health/ready"):
        status, _, body = get(address + path)
        if status != 200:
            problems.append(f"{path} answered {status}: {body[:300]}")

    status, headers, body = get(address + "/v1/nothing-here")
    if status != 404 or "application/problem+json" not in headers.get("content-type", ""):
        problems.append(f"an unknown route answered {status} {headers.get('content-type')}, not a 404 with Problem Details")
    if "x-content-type-options" not in headers:
        problems.append("a response has no security headers")

    # The containers run as in production, where the API description is not public.
    status, _, _ = get(address + "/openapi/v1.json")
    if status != 404:
        problems.append(f"/openapi/v1.json answered {status}: only Development may serve it")
    return problems


def containers(compose_file: Path) -> list[str]:
    command = ["docker", "compose", "--file", str(compose_file), "--profile", "apps", "ps", "--all", "--format", "json"]
    output = subprocess.run(command, capture_output=True, text=True, check=True).stdout
    services = {service["Service"]: service for service in map(json.loads, output.splitlines())}
    problems = [f"{name} is not running" for name in sorted(RUNTIME - set(services))]
    problems += [
        f"{name} is {services[name]['State']} and {services[name]['Health'] or 'has no health'}"
        for name in sorted(RUNTIME & set(services))
        if services[name]["Health"] != "healthy"
    ]
    migrator = services.get("migrator")
    if migrator is None or migrator["State"] != "exited" or migrator["ExitCode"] != 0:
        problems.append("the migrator did not finish successfully")
    return problems


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--address", default="http://localhost:8080")
    parser.add_argument("--compose-file", type=Path, default=ROOT / "deploy" / "compose.yaml")
    arguments = parser.parse_args()

    problems = containers(arguments.compose_file) + api(arguments.address)
    for problem in problems:
        print(f"error: {problem}.", file=sys.stderr)
    if problems:
        sys.exit(1)
    print("Smoke test passed.")


if __name__ == "__main__":
    main()
