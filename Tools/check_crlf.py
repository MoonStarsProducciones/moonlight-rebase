#!/usr/bin/env python3
# SPDX-License-Identifier: MIT

import subprocess
import sys


def main() -> int:
    result = subprocess.run(
        ["git", "grep", "--cached", "-I", "-l", "-e", "\r"],
        capture_output=True,
        text=True,
    )

    if result.returncode == 0:
        for path in result.stdout.splitlines():
            print(
                f"::error file={path},title=File contains CRLF line endings::"
                f"The file '{path}' contains a carriage return. Use LF line endings."
            )
        return 1

    if result.returncode == 1:
        return 0

    sys.stderr.write(result.stderr)
    return result.returncode


if __name__ == "__main__":
    sys.exit(main())
