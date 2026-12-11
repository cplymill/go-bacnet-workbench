"""Make a read-only drag-to-Applications DMG from a verified Workbench .app."""
import argparse
import hashlib
import json
from pathlib import Path
import plistlib
import re
import struct
import subprocess
import sys
import tempfile

PRODUCT = "Go BACnet Workbench"
ARCHITECTURES = {
    "osx-arm64": ("Apple-Silicon", 0x0100000C),
    "osx-x64": ("Intel", 0x01000007),
}


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def image_name(app):
    contents = app / "Contents"
    resources = contents / "Resources"
    runtime = resources / "Runtime"
    info = plistlib.loads((contents / "Info.plist").read_bytes())
    receipt = json.loads((resources / "STACK-DEPENDENCY.json").read_bytes())
    version = info["CFBundleShortVersionString"]
    if (info["CFBundleIdentifier"] != "com.cplymill.gobacnetworkbench"
            or info["CFBundleName"] != PRODUCT or info["CFBundleDisplayName"] != PRODUCT
            or info["CFBundleExecutable"] != "GoBACnetWorkbench"
            or not re.fullmatch(r"\d+\.\d+\.\d+", version)
            or version != info["CFBundleVersion"] or version != receipt["applicationVersion"]):
        raise ValueError("Unexpected Workbench bundle identity or version")
    label, cpu = ARCHITECTURES[receipt["runtime"]]
    engine = runtime / "bacnet-explorer-engine"
    if receipt["implementationSourceIncluded"] is not False or digest(engine) != receipt["engineSHA256"]:
        raise ValueError("Engine does not match its distribution receipt")
    for path in (contents / "MacOS/GoBACnetWorkbench", runtime / "GoBACnetWorkbench", engine):
        with path.open("rb") as stream:
            if stream.read(8) != struct.pack("<II", 0xFEEDFACF, cpu):
                raise ValueError(f"Wrong architecture for {path.name}")
    return f"GoBACnetWorkbench-{version}-Mac-{label}.dmg"


def run(*args):
    subprocess.run(args, check=True)


def verify(app):
    run("/usr/bin/codesign", "--verify", "--deep", "--strict", app)


def package(app, output):
    name = image_name(app)
    verify(app)
    output.mkdir(parents=True, exist_ok=True)
    destination = output / name
    if destination.exists():
        raise FileExistsError(destination)
    with tempfile.TemporaryDirectory(dir=output) as tmp:
        staging = Path(tmp) / "staging"
        staging.mkdir()
        run("/usr/bin/ditto", app, staging / (PRODUCT + ".app"))
        (staging / "Applications").symlink_to("/Applications")
        disk = Path(tmp) / name
        hdiutil = "/usr/bin/hdiutil"
        run(hdiutil, "create", "-srcfolder", staging, "-volname", PRODUCT,
            "-fs", "HFS+", "-format", "UDZO", disk)
        run(hdiutil, "verify", disk)
        mount = Path(tmp) / "mounted"
        mount.mkdir()
        run(hdiutil, "attach", "-readonly", "-nobrowse", "-mountpoint", mount, disk)
        try:
            installed = mount / (PRODUCT + ".app")
            verify(installed)
            if image_name(installed) != name or (mount / "Applications").readlink() != Path("/Applications"):
                raise ValueError("Invalid mounted disk image")
        finally:
            run(hdiutil, "detach", mount)
        destination.hardlink_to(disk)
    print(f"{digest(destination)}  {name}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("app", type=Path, help="Path to the verified .app bundle")
    parser.add_argument("--output", type=Path, default=Path("bin"))
    parser.add_argument("--check-name", action="store_true", help="Check metadata and architecture only")
    args = parser.parse_args()
    if args.check_name:
        print(image_name(args.app))
    elif sys.platform != "darwin":
        parser.error("DMG creation requires macOS")
    else:
        package(args.app.resolve(), args.output.resolve())
