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
ICON_NAME = "GoBACnetWorkbench.icns"
ARTWORK = Path(__file__).resolve().parents[1] / "desktop/BACnetExplorer/app.ico"
ARCHITECTURES = {
    "osx-arm64": ("Apple-Silicon", 0x0100000C),
    "osx-x64": ("Intel", 0x01000007),
}


def mac_icon():
    """Wrap the original Workbench PNG frames in an ICNS container without resampling."""
    data = ARTWORK.read_bytes()
    reserved, kind, count = struct.unpack_from("<HHH", data)
    if (reserved, kind) != (0, 1):
        raise ValueError("Invalid Workbench icon")
    frames = {}
    for i in range(count):
        width, height, length, offset = struct.unpack_from("<BB6xII", data, 6 + 16 * i)
        png = data[offset:offset + length]
        size = width or 256
        if (len(png) != length or width != height or not png.startswith(b"\x89PNG\r\n\x1a\n")
                or struct.unpack_from(">II", png, 16) != (size, size)):
            raise ValueError("Invalid PNG frame in Workbench icon")
        frames[size] = png

    def chunk(tag, payload):
        return struct.pack(">4sI", tag, 8 + len(payload)) + payload

    sizes = {b"icp4": 16, b"icp5": 32, b"icp6": 64, b"ic07": 128, b"ic08": 256,
             b"ic11": 32, b"ic12": 64, b"ic13": 256}
    return chunk(b"icns", b"".join(chunk(tag, frames[size]) for tag, size in sizes.items()))


def prepare_icon(app):
    """Run while assembling the bundle, before sealing the resources and signing."""
    contents = app / "Contents"
    plist = contents / "Info.plist"
    info = plistlib.loads(plist.read_bytes())
    if info.get("CFBundleIdentifier") != "com.cplymill.gobacnetworkbench" or (contents / "_CodeSignature").exists():
        raise ValueError("Prepare the icon only in an unsealed Workbench staging bundle")
    (contents / "Resources" / ICON_NAME).write_bytes(mac_icon())
    info["CFBundleIconFile"] = ICON_NAME
    plist.write_bytes(plistlib.dumps(info, sort_keys=False))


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
    icon = resources / ICON_NAME
    if info.get("CFBundleIconFile") != ICON_NAME or not icon.is_file() or icon.read_bytes() != mac_icon():
        raise ValueError("Missing or incorrect Workbench application icon")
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
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--check-name", action="store_true", help="Check bundle identity, icon and architecture")
    mode.add_argument("--prepare-icon", action="store_true", help="Set the icon in a staging bundle before signing")
    args = parser.parse_args()
    if args.prepare_icon:
        prepare_icon(args.app)
    elif args.check_name:
        print(image_name(args.app))
    elif sys.platform != "darwin":
        parser.error("DMG creation requires macOS")
    else:
        package(args.app.resolve(), args.output.resolve())
