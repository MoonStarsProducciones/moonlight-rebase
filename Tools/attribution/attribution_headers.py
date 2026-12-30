#!/usr/bin/env python3
# SPDX-License-Identifier: MIT

from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path, PurePosixPath

SKIP_DIRS = {".git", ".hg", ".svn", "bin", "obj", "node_modules", "__pycache__"}
HEADER_SCAN_LINES = 120
SPDX_LICENSE = "SPDX-License-Identifier:"
DEFAULT_LICENSE = "MIT"

PROJECT_PREFIXES = (
    "Content.Common.Moonlight/",
    "Content.Shared.Moonlight/",
    "Content.Client.Moonlight/",
    "Content.Server.Moonlight/",
)
MOONLIGHT_DIR_NAME = "_Moonlight"
CONTENT_SUFFIXES = {".cs", ".xaml", ".yml", ".yaml", ".xml", ".ftl"}
EXACT_PATHS = {
    "Content.Shared/Humanoid/Prototypes/SpeciesPrototype.Moonlight.cs",
    "Tools/check_crlf.py",
}
ATTRIBUTION_SIDECARS = {"attribution.yml", "attributions.yml"}


def is_moonlight_owned(rel: str) -> bool:
    path = PurePosixPath(rel)
    if path.name in ATTRIBUTION_SIDECARS:
        return False
    if path.name.endswith(".Moonlight.cs"):
        return True
    if rel in EXACT_PATHS:
        return True
    if path.parent == PurePosixPath("Tools/attribution") and path.suffix == ".py":
        return True
    if path.suffix not in CONTENT_SUFFIXES:
        return False
    if rel.startswith(PROJECT_PREFIXES):
        return True
    return MOONLIGHT_DIR_NAME in path.parts[:-1]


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


def header_state(text: str) -> tuple[str, list[str]]:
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


def process_file(path: Path, root: Path, check: bool = False) -> tuple[bool, bool]:
    """Return (problem_found, changed)."""
    try:
        rel = path.resolve().relative_to(root.resolve()).as_posix()
    except ValueError:
        return False, False
    if not is_moonlight_owned(rel):
        return False, False

    text, has_bom, newline = decode_file(path)
    state, details = header_state(text)
    if state == "ok":
        return False, False
    if state in {"duplicate", "malformed"}:
        detail = f"values={details!r}" if details else "empty value"
        print(f"{rel}: invalid SPDX header ({state}; {detail})", file=sys.stderr)
        return True, False
    if check:
        print(f"{rel}: missing {SPDX_LICENSE} header", file=sys.stderr)
        return True, False

    header = comment_header(rel, DEFAULT_LICENSE).replace("\n", newline)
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
    parser.add_argument("--all", action="store_true", help="Inspect every Moonlight-owned file in the repository")
    parser.add_argument("--root", type=Path, default=Path.cwd(), help="Repository root")
    args = parser.parse_args(argv)

    root = args.root.resolve()
    if args.all:
        candidates = []
        for path in iter_repo_files(root):
            rel = path.relative_to(root).as_posix()
            if is_moonlight_owned(rel):
                candidates.append(path)
    else:
        candidates = [Path(name) if Path(name).is_absolute() else root / name for name in args.filenames]

    problems = False
    for path in candidates:
        if not path.is_file():
            continue
        try:
            problem, _ = process_file(path, root, check=args.check)
        except (OSError, UnicodeDecodeError) as exc:
            print(f"{path}: {exc}", file=sys.stderr)
            problems = True
            continue
        problems = problems or problem

    return 1 if problems else 0


if __name__ == "__main__":
    raise SystemExit(main())
