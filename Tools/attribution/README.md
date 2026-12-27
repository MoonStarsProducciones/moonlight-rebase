# Attribution Header Tool

`attribution_headers.py` adds a missing SPDX license header to imported or
Moonlight-owned files listed in `attribution_rules.json`.

- It is safe: existing comments, `SPDX-FileCopyrightText` lines, and
  provenance lines are never removed or rewritten. When a configured rule's
  license changes, the license identifier is updated to match the rule.
- Pre-commit runs it on changed files.
- CI runs `python Tools/attribution/attribution_headers.py --check --all` to
  audit the whole tree.

When a port adds Moonlight-owned files in a new normal resource path, add that
path to `attribution_rules.json` so future edits are automatically checked.
Ported and adapted files need their license and `Ported from:` line added
manually; the automatic rule only inserts the license identifier.
