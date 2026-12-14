# Go BACnet Workbench for Mac

Choose **Apple menu → About This Mac**, then download the matching disk image.

- **Apple chip** — [Mac Apple Silicon](https://github.com/cplymill/go-bacnet-workbench/releases/download/v0.2.34/GoBACnetWorkbench-0.2.34-Mac-Apple-Silicon.dmg)
- **Intel processor** — [Mac Intel](https://github.com/cplymill/go-bacnet-workbench/releases/download/v0.2.34/GoBACnetWorkbench-0.2.34-Mac-Intel.dmg)

## Install in Applications

1. Quit Go BACnet Workbench if it is open.
2. Open the DMG. Drag **Go BACnet Workbench** onto **Applications** in the
   disk image window. To update an older copy, choose **Replace**.
3. Eject the disk image and open **Go BACnet Workbench** from **Applications**.

Both builds target macOS 14 or later and include the runtime, engine and license
notices. The 0.2.34 builds are ad hoc signed and have not been notarized.
macOS may block launch. See the [release notes](https://github.com/cplymill/go-bacnet-workbench/releases/tag/v0.2.34)
for the package checks and limitations.

When the app is active, the menu beside the Apple logo should read
**Go BACnet Workbench** on both Apple Silicon and Intel. Choose **About Go BACnet
Workbench** in that menu or **About** beside **Open workspace** to check the
running version, Mac architecture and licensing details.

## Connect and inspect a device

1. In **Connection settings**, select the transport and local interface. Check
   its directed broadcast address for BACnet/IPv4.
2. Select **Connect**. Respond to the macOS Local Network prompt if it appears.
   If the initial read fails while the prompt is open, use **Retry read** when
   offered. Workbench's permission is under **System Settings → Privacy &
   Security → Local Network**.
3. Select a device in the sidebar to load its objects. Choose an object to see
   its properties in **Explorer**. Use **Refresh properties** to repeat the read.

## Watches, snapshots and priorities

- Select points in Explorer and choose **Watch selected**. **Watch & trends**
  opens with the first watch highlighted. Choose **Read now** or **Start
  polling** to collect values. You can also subscribe to COV or export history.
- In **Snapshots**, capture a **Quick** or **Full device** baseline. Compare live
  or against a saved file of the same mode and binding. **Export differences**
  saves CSV. See the [snapshot guide](PRIORITY_BASELINES.md).
- Select the intended priority cell before choosing **Relinquish selected**.
  PV6 is reserved. **Write changes…** sends staged edits to the selected object.
- Select a Schedule or Calendar object in Explorer to open its visual editor.

See the [eight-page workspace notes](releases/mac-workspace-preview.md) for the
tested workflows and platform limits.
