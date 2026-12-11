import unittest
from collections import Counter
from pathlib import Path
from xml.etree import ElementTree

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
