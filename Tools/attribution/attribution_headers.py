#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Ensure Moonlight-owned files carry the configured SPDX license header.

The tool inserts missing headers and re-applies the configured license
identifier. Existing comments, copyright lines, and provenance lines are
preserved.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
from functools import lru_cache
from pathlib import Path

TOOL_DIR = Path(__file__).resolve().parent
DEFAULT_RULES = TOOL_DIR / "attribution_rules.json"
SKIP_DIRS = {".git", ".hg", ".svn", "bin", "obj", "node_modules", "__pycache__"}
HEADER_SCAN_LINES = 120
SPDX_LICENSE = "SPDX-License-Identifier:"


def load_rules(path: Path) -> list[dict]:
    data = json.loads(path.read_text(encoding="utf-8"))
    rules = data.get("rules", [])
    if not isinstance(rules, list):
        raise ValueError(f"{path} must contain a 'rules' list")
    return rules


@lru_cache(maxsize=None)
def glob_to_regex(pattern: str) -> re.Pattern[str]:
    parts: list[str] = []
    i = 0
    while i < len(pattern):
        char = pattern[i]
        if char == "*" and i + 1 < len(pattern) and pattern[i + 1] == "*":
            parts.append(".*")
            i += 2
        elif char == "*":
            parts.append("[^/]*")
            i += 1
        elif char == "?":
            parts.append("[^/]")
            i += 1
        else:
            parts.append(re.escape(char))
            i += 1
    return re.compile("^" + "".join(parts) + "$")


def matching_rule(rel: str, rules: list[dict]) -> dict | None:
    for rule in rules:
        extensions = rule.get("extensions")
        if extensions and Path(rel).suffix not in extensions:
            continue
        for pattern in rule.get("paths", []):
            if glob_to_regex(pattern).match(rel):
                return rule
    return None


def comment_header(rel: str, license_id: str) -> str:
    suffix = Path(rel).suffix.lower()
    if suffix == ".cs":
        return f"// {SPDX_LICENSE} {license_id}\n\n"
    if suffix in {".xaml", ".xml", ".md"}:
        return f"<!--\n{SPDX_LICENSE} {license_id}\n-->\n\n"
    return f"# {SPDX_LICENSE} {license_id}\n\n"


def decode_file(path: Path) -> tuple[str, bool, str]:
    raw = path.read_bytes()
    has_bom = raw.startswith(b"\xef\xbb\xbf")
    text = raw[3:].decode("utf-8") if has_bom else raw.decode("utf-8")
    newline = "\r\n" if "\r\n" in text else "\n"
    return text, has_bom, newline


def encode_file(text: str, has_bom: bool) -> bytes:
    raw = text.encode("utf-8")
    return (b"\xef\xbb\xbf" + raw) if has_bom else raw


def header_state(text: str, newline: str) -> tuple[str, list[str]]:
    """Return (state, details): state is ok, missing, duplicate, or malformed."""
    lines = text.splitlines()[:HEADER_SCAN_LINES]
    found: list[str] = []
    for line in lines:
        stripped = line.strip()
        if stripped.startswith("//"):
            content = stripped[2:].strip()
        elif stripped.startswith("#"):
            content = stripped[1:].strip()
        elif stripped.startswith("SPDX-License-Identifier:"):
            content = stripped
        else:
            continue
        if SPDX_LICENSE not in content:
            continue
        value = content.split(SPDX_LICENSE, 1)[1].strip()
        if value.endswith("-->"):
            value = value[:-3].strip()
        found.append(value)
    if not found:
        return "missing", []
    if len(found) > 1:
        return "duplicate", found
    if not found[0]:
        return "malformed", found
    return "ok", found


def insertion_point(text: str) -> int:
    """Keep declarations/shebangs first and insert before ordinary content."""
    if text.startswith("#!"):
        end = text.find("\n")
        if end != -1:
            return end + 1
    if text.startswith("<?xml"):
        end = text.find("\n")
        if end != -1:
            return end + 1
    return 0


def replace_license(text: str, license_id: str) -> tuple[str, bool]:
    """Replace the first SPDX license identifier value, preserving line shape."""
    lines = text.splitlines(keepends=True)
    for index, line in enumerate(lines[:HEADER_SCAN_LINES]):
        if SPDX_LICENSE not in line:
            continue
        before, after = line.split(SPDX_LICENSE, 1)
        body = after.rstrip("\r\n")
        ending = after[len(body):]
        suffix = " -->" if body.strip().endswith("-->") else ""
        lines[index] = f"{before}{SPDX_LICENSE} {license_id}{suffix}{ending}"
        return "".join(lines), True
    return text, False


def process_file(path: Path, root: Path, rules: list[dict], check: bool = False) -> tuple[bool, bool]:
    """Return (problem_found, changed)."""
    try:
        rel = path.resolve().relative_to(root.resolve()).as_posix()
    except ValueError:
        return False, False
    rule = matching_rule(rel, rules)
    if rule is None:
        return False, False

    text, has_bom, newline = decode_file(path)
    expected = rule["license"]
    state, details = header_state(text, newline)
    if state == "ok":
        if details[0] == expected:
            return False, False
        if check:
            print(f"{rel}: license mismatch (expected {expected}, found {details[0]})", file=sys.stderr)
            return True, False
        new_text, changed = replace_license(text, expected)
        if not changed:
            print(f"{rel}: could not update SPDX license identifier", file=sys.stderr)
            return True, False
        path.write_bytes(encode_file(new_text, has_bom))
        print(f"Updated SPDX license: {rel} ({details[0]} -> {expected})")
        return False, True
    if state in {"duplicate", "malformed"}:
        detail = f"values={details!r}" if details else "empty value"
        print(f"{rel}: invalid SPDX header ({state}; {detail})", file=sys.stderr)
        return True, False
    if check:
        print(f"{rel}: missing {SPDX_LICENSE} header", file=sys.stderr)
        return True, False

    header = comment_header(rel, expected).replace("\n", newline)
    pos = insertion_point(text)
    text = text[:pos] + header + text[pos:]
    path.write_bytes(encode_file(text, has_bom))
    print(f"Updated SPDX header: {rel}")
    return False, True


def iter_repo_files(root: Path):
    for directory, dirnames, filenames in os.walk(root):
        dirnames[:] = [d for d in dirnames if d not in SKIP_DIRS]
        for filename in filenames:
            yield Path(directory) / filename


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("filenames", nargs="*", help="Files to inspect (default: pre-commit file list)")
    parser.add_argument("--check", action="store_true", help="Report problems without changing files")
    parser.add_argument("--all", action="store_true", help="Inspect every matching file in the repository")
    parser.add_argument("--root", type=Path, default=Path.cwd(), help="Repository root")
    parser.add_argument("--rules", type=Path, default=DEFAULT_RULES, help="Attribution rules JSON")
    args = parser.parse_args(argv)

    root = args.root.resolve()
    try:
        rules = load_rules(args.rules)
    except (OSError, ValueError, json.JSONDecodeError) as exc:
        print(f"Unable to load attribution rules: {exc}", file=sys.stderr)
        return 2

    if args.all:
        candidates = []
        for path in iter_repo_files(root):
            rel = path.relative_to(root).as_posix()
            if matching_rule(rel, rules) is not None:
                candidates.append(path)
    else:
        candidates = [Path(name) if Path(name).is_absolute() else root / name for name in args.filenames]

    problems = False
    for path in candidates:
        if not path.is_file():
            continue
        try:
            problem, _ = process_file(path, root, rules, check=args.check)
        except (OSError, UnicodeDecodeError) as exc:
            print(f"{path}: {exc}", file=sys.stderr)
            problems = True
            continue
        problems = problems or problem

    return 1 if problems else 0


if __name__ == "__main__":
    raise SystemExit(main())
