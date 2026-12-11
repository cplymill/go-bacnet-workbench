# macOS preview

Choose the Apple Silicon (`osx-arm64`) or Intel (`osx-x64`) archive from the
[v0.2.31 release](https://github.com/cplymill/go-bacnet-workbench/releases/tag/v0.2.31).
Extract the ZIP and copy **Go BACnet Workbench.app** to Applications. To update,
quit Workbench and replace the previous copy. The bundles target macOS 14 or
later and include the runtime, engine and license notices. The preview uses ad
hoc signing. macOS may block launch. Intel runtime validation remains pending.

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
- In **Snapshots**, capture or load a baseline, choose **Compare live**, and
  use **Export differences** to save the changes as CSV.
- Select the intended priority cell before choosing **Relinquish selected**.
  PV6 is reserved. **Write changes…** sends staged edits to the selected object.
- Select a Schedule or Calendar object in Explorer to open its visual editor.

See the [eight-page workspace notes](releases/mac-workspace-preview.md) for the
tested workflows and platform limits.
