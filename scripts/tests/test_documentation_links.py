from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from scripts.check_documentation import check_links


class DocumentationLinksTests(unittest.TestCase):
    def test_links_and_headings(self):
        with TemporaryDirectory() as temporary:
            root = Path(temporary).resolve()
            (root / "Guide name.md").write_text("# Set up\n# Set up\n", encoding="utf-8")
            (root / "README.md").write_text(
                "[Same page](#intro)\n"
                "# Intro\n"
                "[Guide](<Guide name.md#set-up-1>)\n"
                "[Missing](missing.md)\n"
                "[Missing heading](Guide%20name.md#unknown)\n"
                "[External](https://example.com/absent)\n"
                "~~~markdown\n"
                "[Example](not-a-link.md)\n"
                "~~~\n",
                encoding="utf-8",
            )
            self.assertEqual(check_links(root, ["README.md"]), [
                "README.md:4: missing relative link target missing.md",
                "README.md:5: missing Markdown heading Guide%20name.md#unknown",
            ])
