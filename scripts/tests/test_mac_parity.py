import json
import plistlib
import struct
import sys
import tempfile
import unittest
from collections import Counter
from pathlib import Path
from xml.etree import ElementTree

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from package_mac import ARCHITECTURES, ICON_NAME, PRODUCT, digest, image_name, prepare_icon

DESKTOP = Path(__file__).resolve().parents[2] / "desktop"


def navigation(path):
    root = ElementTree.parse(path)
    tabs = [node.get("Header") for node in root.iter() if node.tag.endswith("}TabItem")]
    actions = Counter((node.get("Click"), node.get("Content")) for node in root.iter() if node.get("Click"))
    return tabs, actions


class MacParityTests(unittest.TestCase):
    def test_windows_pages_and_actions_are_present_on_mac(self):
        for name in ["MainWindow", "ScheduleEditorControl", "CalendarEditorControl", "OperationAlert"]:
            with self.subTest(view=name):
                windows = navigation(DESKTOP / "BACnetExplorer" / (name + ".xaml"))
                mac = navigation(DESKTOP / "CrossPlatform" / (name + ".axaml"))
                if name == "OperationAlert":
                    # macOS can initially reject UDP while its Local Network prompt is open.
                    windows[1][("RetryRead", "Retry read")] += 1
                self.assertEqual(windows, mac)


class MacIconTests(unittest.TestCase):
    def test_both_architectures_require_the_icon_before_signing(self):
        for rid, (label, cpu) in ARCHITECTURES.items():
            with self.subTest(rid=rid), tempfile.TemporaryDirectory() as tmp:
                app = Path(tmp) / (PRODUCT + ".app")
                contents = app / "Contents"
                resources = contents / "Resources"
                runtime = resources / "Runtime"
                runtime.mkdir(parents=True)
                (contents / "MacOS").mkdir()
                plist = contents / "Info.plist"
                plist.write_bytes(plistlib.dumps({
                    "CFBundleIdentifier": "com.cplymill.gobacnetworkbench",
                    "CFBundleExecutable": "GoBACnetWorkbench", "CFBundleName": PRODUCT,
                    "CFBundleDisplayName": PRODUCT, "CFBundleVersion": "1.2.3",
                    "CFBundleShortVersionString": "1.2.3",
                }))
                engine = runtime / "bacnet-explorer-engine"
                for path in [contents / "MacOS/GoBACnetWorkbench", runtime / "GoBACnetWorkbench", engine]:
                    path.write_bytes(struct.pack("<II", 0xFEEDFACF, cpu))
                (resources / "STACK-DEPENDENCY.json").write_text(json.dumps({
                    "applicationVersion": "1.2.3", "runtime": rid, "implementationSourceIncluded": False,
                    "engineSHA256": digest(engine),
                }))
                with self.assertRaisesRegex(ValueError, "icon"):
                    image_name(app)
                prepare_icon(app)
                icon = resources / ICON_NAME
                self.assertEqual(plistlib.loads(plist.read_bytes())["CFBundleIconFile"], ICON_NAME)
                self.assertEqual(struct.unpack_from(">4sI", icon.read_bytes()), (b"icns", icon.stat().st_size))
                self.assertEqual(image_name(app), f"GoBACnetWorkbench-1.2.3-Mac-{label}.dmg")
                (contents / "_CodeSignature").mkdir()
                with self.assertRaisesRegex(ValueError, "unsealed"):
                    prepare_icon(app)
                icon.write_bytes(b"bad")
                with self.assertRaisesRegex(ValueError, "icon"):
                    image_name(app)
