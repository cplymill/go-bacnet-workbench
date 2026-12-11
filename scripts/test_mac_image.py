"""Exercise a release disk image in isolation on a matching macOS runner."""
import json
import os
from pathlib import Path
import platform
import subprocess
import sys
import tempfile
import time

from package_mac import PRODUCT, image_name, run, verify


def launch(app):
    # Open the packaged app host itself. Only stop the test process we start.
    with subprocess.Popen([app / "Contents/MacOS/GoBACnetWorkbench"]) as proc:
        try:
            for _ in range(60):
                if proc.poll() is not None:
                    raise RuntimeError(f"App exited during startup: {proc.returncode}")
                children = subprocess.check_output(["ps", "-axww", "-o", "ppid=,command="], text=True)
                if any(line.strip().startswith(f"{proc.pid} ") and "bacnet-explorer-engine" in line
                       for line in children.splitlines()):
                    break
                time.sleep(0.5)
            else:
                raise RuntimeError("The launched app did not start its engine")
            run("swift", "-e", """
import CoreGraphics
import Foundation
let pid = APP_PID
for _ in 0..<30 {
    let windows = CGWindowListCopyWindowInfo(.optionOnScreenOnly, kCGNullWindowID) as? [[String:Any]] ?? []
    for w in windows where w[kCGWindowOwnerPID as String] as? Int == pid {
        if let b = w[kCGWindowBounds as String] as? [String:Any],
           ((b["Width"] as? NSNumber)?.intValue ?? 0) >= 800,
           ((b["Height"] as? NSNumber)?.intValue ?? 0) >= 500 {
            print("PASS: packaged Workbench window visible")
            exit(0)
        }
    }
    Thread.sleep(forTimeInterval: 0.5)
}
exit(1)
""".replace("APP_PID", str(proc.pid)))
        finally:
            if proc.poll() is None:
                proc.terminate()
                proc.wait(timeout=10)


def check(disk):
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        mount = root / "mounted"
        mount.mkdir()
        apps = root / "Applications"
        apps.mkdir()
        app = apps / (PRODUCT + ".app")
        run("hdiutil", "attach", "-readonly", "-nobrowse", "-mountpoint", mount, disk)
        try:
            if (mount / "Applications").readlink() != Path("/Applications"):
                raise ValueError("Invalid Applications shortcut")
            run("ditto", mount / app.name, app)
        finally:
            run("hdiutil", "detach", mount)
        verify(app)
        if image_name(app) != disk.name:
            raise ValueError("Image name differs from copied app")
        resources = app / "Contents/Resources"
        receipt = json.loads((resources / "STACK-DEPENDENCY.json").read_bytes())
        runtime = {"arm64": "osx-arm64", "x86_64": "osx-x64"}[platform.machine()]
        if receipt["runtime"] != runtime or receipt["appSourceCommit"] != os.environ["GITHUB_SHA"]:
            raise ValueError("Wrong release commit or architecture")
        engine = resources / "Runtime/bacnet-explorer-engine"
        answer = subprocess.check_output([engine], input=b'{"id":1,"op":"system","args":{}}\n', timeout=15)
        if json.loads(answer)["result"]["version"] != receipt["applicationVersion"]:
            raise ValueError("Engine and application versions differ")
        launch(app)
        print("PASS: copied, ejected and launched with the packaged engine", disk.name)


if __name__ == "__main__":
    check(Path(sys.argv[1]).resolve())
