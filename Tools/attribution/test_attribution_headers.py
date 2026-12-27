# SPDX-License-Identifier: MIT

from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import attribution_headers as headers


class AttributionHeadersTests(unittest.TestCase):
    def setUp(self) -> None:
        self._tmp = tempfile.TemporaryDirectory()
        self.root = Path(self._tmp.name)
        self.rules = headers.load_rules(headers.DEFAULT_RULES)

    def tearDown(self) -> None:
        self._tmp.cleanup()

    def write(self, rel: str, text: str | bytes) -> Path:
        path = self.root / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        if isinstance(text, bytes):
            path.write_bytes(text)
        else:
            path.write_text(text, encoding="utf-8", newline="")
        return path

    def run_tool(self, *args: str, check: bool = True) -> tuple[bool, bool]:
        path = self.root / args[0]
        return headers.process_file(path, self.root, self.rules, check=check)

    def test_inserts_cs_header_before_existing_comments_and_is_idempotent(self) -> None:
        path = self.write(
            "Content.Client.Moonlight/Entry/TestSystem.cs",
            "// Existing upstream comment\nusing Robust.Shared;\nnamespace Test;\n",
        )
        problem, changed = headers.process_file(path, self.root, self.rules, check=False)
        self.assertFalse(problem)
        self.assertTrue(changed)
        text = path.read_text(encoding="utf-8")
        self.assertTrue(text.startswith("// SPDX-License-Identifier: MIT\n\n// Existing upstream comment\n"))
        problem, changed = headers.process_file(path, self.root, self.rules, check=False)
        self.assertFalse(problem)
        self.assertFalse(changed)

    def test_inserts_xaml_and_yaml_and_ftl_headers(self) -> None:
        xaml = self.write("Content.Client.Moonlight/Test.xaml", "<UserInterface />\n")
        yaml = self.write("Resources/Prototypes/_Moonlight/Species/shadekin.yml", "# header\n- type: species\n")
        ftl = self.write("Resources/Locale/en-US/_Moonlight/species/shadekin.ftl", "# existing\nkey = value\n")
        for path in (xaml, yaml, ftl):
            problem, changed = headers.process_file(path, self.root, self.rules, check=False)
            self.assertFalse(problem, path)
            self.assertTrue(changed, path)
        self.assertTrue(xaml.read_text(encoding="utf-8").startswith("<!--\nSPDX-License-Identifier: MIT\n-->\n\n"))
        self.assertTrue(yaml.read_text(encoding="utf-8").startswith("# SPDX-License-Identifier: LicenseRef-Starlight\n"))
        self.assertTrue(ftl.read_text(encoding="utf-8").startswith("# SPDX-License-Identifier: LicenseRef-Starlight\n"))

    def test_preserves_existing_spdx_copyright_and_provenance(self) -> None:
        text = (
            "// SPDX-FileCopyrightText: 2026 Example\n"
            "// SPDX-License-Identifier: LicenseRef-Starlight\n"
            "// Ported from: https://example.test/commit/file.cs\n\n"
            "namespace Test;\n"
        )
        path = self.write("Content.Server.Moonlight/Shadekin/ShadekinSystem.cs", text)
        problem, changed = headers.process_file(path, self.root, self.rules, check=True)
        self.assertFalse(problem)
        self.assertFalse(changed)
        self.assertEqual(path.read_text(encoding="utf-8"), text)

    def test_reapplies_configured_license_while_preserving_other_lines(self) -> None:
        text = (
            "// SPDX-FileCopyrightText: 2026 Example\n"
            "// SPDX-License-Identifier: LicenseRef-Starlight\n"
            "// Ported from: https://example.test/commit/file.cs\n\n"
            "namespace Test;\n"
        )
        path = self.write("Content.Client.Moonlight/Legacy.cs", text)
        self.assertTrue(headers.process_file(path, self.root, self.rules, check=True)[0])
        problem, changed = headers.process_file(path, self.root, self.rules, check=False)
        self.assertFalse(problem)
        self.assertTrue(changed)
        expected = text.replace("LicenseRef-Starlight", "MIT")
        self.assertEqual(path.read_text(encoding="utf-8"), expected)
        self.assertFalse(headers.process_file(path, self.root, self.rules, check=True)[0])

    def test_xml_declaration_stays_first(self) -> None:
        path = self.write(
            "Resources/ServerInfo/_Moonlight/Guidebook/Mobs/Shadekin.xml",
            '<?xml version="1.0"?>\n<Document />\n',
        )
        problem, changed = headers.process_file(path, self.root, self.rules, check=False)
        self.assertFalse(problem)
        self.assertTrue(changed)
        text = path.read_text(encoding="utf-8")
        self.assertTrue(text.startswith('<?xml version="1.0"?>\n<!--\nSPDX-License-Identifier: LicenseRef-Starlight\n-->\n'))

    def test_check_mode_reports_missing_without_writing(self) -> None:
        original = "using Robust.Shared;\n"
        path = self.write("Content.Common.Moonlight/Test.cs", original)
        problem, changed = headers.process_file(path, self.root, self.rules, check=True)
        self.assertTrue(problem)
        self.assertFalse(changed)
        self.assertEqual(path.read_text(encoding="utf-8"), original)

    def test_duplicate_and_malformed_headers_fail(self) -> None:
        duplicate = self.write(
            "Content.Common.Moonlight/Duplicate.cs",
            "// SPDX-License-Identifier: MIT\n// SPDX-License-Identifier: MIT\n",
        )
        malformed = self.write(
            "Content.Common.Moonlight/Malformed.cs",
            "// SPDX-License-Identifier:\n",
        )
        self.assertTrue(headers.process_file(duplicate, self.root, self.rules, check=True)[0])
        self.assertTrue(headers.process_file(malformed, self.root, self.rules, check=True)[0])
        self.assertEqual(duplicate.read_text(encoding="utf-8").count("SPDX-License-Identifier"), 2)

    def test_unmatched_upstream_file_is_untouched(self) -> None:
        original = "// SPDX-License-Identifier: MIT\n// Keep me\n"
        path = self.write("Content.Shared/Chat/SharedChatSystem.cs", original)
        problem, changed = headers.process_file(path, self.root, self.rules, check=False)
        self.assertFalse(problem)
        self.assertFalse(changed)
        self.assertEqual(path.read_text(encoding="utf-8"), original)

    def test_ported_line_without_license_is_flagged_and_fixed(self) -> None:
        path = self.write(
            "Content.Shared.Moonlight/LightDetection/DarkLightComponent.cs",
            "// Ported from: https://example.test/file.cs\nnamespace Test;\n",
        )
        self.assertTrue(headers.process_file(path, self.root, self.rules, check=True)[0])
        self.assertFalse(headers.process_file(path, self.root, self.rules, check=False)[0])
        self.assertIn("SPDX-License-Identifier: LicenseRef-Starlight", path.read_text(encoding="utf-8"))

    def test_preserves_bom_and_crlf(self) -> None:
        original = "\ufeffusing Robust.Shared;\r\nnamespace Test;\r\n".encode("utf-8")
        path = self.write("Content.Client.Moonlight/Bom.cs", original)
        problem, changed = headers.process_file(path, self.root, self.rules, check=False)
        self.assertFalse(problem)
        self.assertTrue(changed)
        raw = path.read_bytes()
        self.assertTrue(raw.startswith(b"\xef\xbb\xbf// SPDX-License-Identifier: MIT\r\n\r\n"))
        self.assertIn(b"using Robust.Shared;\r\n", raw)

    def test_all_check_passes_after_fix(self) -> None:
        files = [
            "Content.Client.Moonlight/Entry/EntryPoint.cs",
            "Resources/Prototypes/_Moonlight/Species/shadekin.yml",
            "Resources/Locale/en-US/_Moonlight/chat/shadekin.ftl",
            "Resources/ServerInfo/_Moonlight/Guidebook/Mobs/Shadekin.xml",
        ]
        for rel in files:
            self.write(rel, "content\n")
        for rel in files:
            headers.process_file(self.root / rel, self.root, self.rules, check=False)
        for rel in files:
            problem, _ = headers.process_file(self.root / rel, self.root, self.rules, check=True)
            self.assertFalse(problem, rel)


if __name__ == "__main__":
    unittest.main()
