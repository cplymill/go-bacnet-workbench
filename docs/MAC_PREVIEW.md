# macOS preview

This guide covers the v0.2.27 download. The [unreleased Mac workspace notes](releases/mac-workspace-preview.md)
describe the eight-tab interface and its Apple Silicon checks.

Choose the Apple Silicon (`osx-arm64`) or Intel (`osx-x64`) ZIP from
[GitHub Releases](https://github.com/cplymill/go-bacnet-workbench/releases/latest).
The v0.2.27 archives contain a self-contained app and matching compiled engine.
Both declare macOS 14 as the package minimum. They are ad hoc signed and have
no Apple Developer ID signature or notarization. macOS may refuse to open them.

Extract the ZIP and copy **Go BACnet Workbench.app** to Applications. For a
manual upgrade, quit Workbench and replace the app with the newer build for
your processor.

Package checks covered both architectures, executable permissions and bundle
signatures. The interface was tested headlessly on Windows. Native launch and
device communication remain unverified for v0.2.27. See the
[v0.2.27 release notes](https://github.com/cplymill/go-bacnet-workbench/releases/tag/v0.2.27).

## Connect and find points

1. Expand **Connection settings** and choose a transport. For BACnet/IPv4,
   Workbench pre-fills one detected interface when available. To use a different
   interface, enter its local address and UDP port in **IPv4 bind** and update
   **Directed broadcast** for that subnet.
2. Select **Connect** to connect and start discovery. Use **Discover devices**
   for another scan. The device list remains in the sidebar.
3. Select a device, then select a point in **Objects & properties** after the
   inventory loads. Use **Refresh inventory** to read it again.

## Watches, priorities and snapshots

- Under **Objects & properties**, select a property and choose **Watch
  property**. In **Watch & trends**, choose **Poll once** or **Start / stop
  polling**. Select a watch to see its chart. **Export samples** saves CSV.
- **Inspect priority array** refreshes the priority grid. Released slots are
  shown as `null`. To write or relinquish an explicit priority, use the
  property editor’s **Command priority** field and the appropriate action.
- Use **Capture baseline**, then **Save workspace** to keep the baseline. Use
  **Compare** and then **Tools & diagnostics → Export result** for the
  comparison JSON. **Export properties** saves the current property rows as JSON.
- **Schedule & calendar** uses daily transitions, time fields and calendar rules.
  The [platform matrix](SPECIFICATION.md#15-platform-feature-matrix) lists the
  differences from the Windows visual editors and file formats.
