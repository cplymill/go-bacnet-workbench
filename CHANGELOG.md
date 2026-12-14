# Changelog

Release tags and published assets remain immutable. Detailed evidence and guides
are in `docs/`; installation downloads are on GitHub Releases.

## [Unreleased]

## [0.2.35] - 2026-12-14

- Align the Mac Watch & trends list and chart with Windows when connection
  settings are expanded. Check both layouts at standard and compact window sizes.
- Windows keeps its existing layout and uses the same release version as Mac.

## [0.2.34] - 2026-12-14

- Show “1 difference” for a single snapshot change. Saved snapshots and
  difference exports keep their existing formats.
- Align forms and toolbars across the desktop apps and label device passwords,
  restart options and event acknowledgment fields.
- Windows and Mac suggest a file extension automatically on download. Stream
  bytes and the Base64 JSON record format are preserved.
- Package the Workbench application icon for the Mac Dock and Finder on both architectures.

## [0.2.33] - 2026-12-14

- Choose Quick or Full device snapshots on Windows and Mac. Compare live or
  against another saved baseline and export differences with property types
  and raw evidence. Older baselines open in Quick mode.
- Select named File objects, see reported size and type, check a content sample,
  and save streams as binary, text or CSV without converting the bytes.
- Show action targets more clearly. Find communication control under
  **Files & device** beside clock and restart actions.

## [0.2.32] - 2026-12-11

- Distribute separate **Mac-Apple-Silicon.dmg** and **Mac-Intel.dmg** downloads.
  Open the image and drag Workbench onto Applications. Both Mac apps use
  ad hoc signing and have not been notarized.
- Update the Windows installer and bundled engines to 0.2.32.

- Label Mac builds **Apple Silicon** or **Intel** in About. Add a macOS
  packaging command for disk images with an Applications shortcut.

## [0.2.31] - 2026-12-11

- Match PV1 through PV16 in saved baselines, workspaces, property exports and
  comparison reports to the Windows and Mac grids. Show `null` or the plain
  command value and preserve raw data, read errors and datatype changes.
- Keep **Watch selected** clicks during point inspection on Windows and Mac.
  Open **Watch & trends**, highlight the first requested watch and explain
  how to add points when the list is empty.

## [0.2.30] - 2026-12-11

- Add **About** on Windows and both Mac builds with the running version,
  platform and licensing details. The native **About Go BACnet Workbench**
  command on macOS opens the same dialog.
- Show **Go BACnet Workbench** in the macOS application menu on Apple Silicon
  and Intel. The previous release showed the default Avalonia application name.

## [0.2.29] - 2026-12-11

- Give Mac grid values more room and show full text on hover.
- Show weekdays by name in compound date-time previews. Explain invalid
  hexadecimal input and identify the failing Base64 record before upload.
- Fix Mac object refresh after rediscovery and keep routed devices in the tree.
- Require explicit confirmation before joining an MS/TP trunk on Windows,
  matching the Mac prompt. Record declined connections as canceled.
- Report canceled file pickers in Activity and open the visual editor for
  successfully read empty Calendar and Schedule exception lists.
- Preserve the engine's final reply if it exits immediately after responding.
- Keep surviving Explorer selections after creating or deleting objects. Count
  only successful observations and limit the Logs filter to log objects.
- Record declined commands as canceled, clear device passwords on cancellation,
  and explain invalid array indices and discovery limits in plain language.
- Keep Windows priority writes and releases on the selected slot after column
  reordering. Canceling an edit now restores the pending summary on both desktops.
- Preserve Explorer observations through database export and object management,
  and stop polling when the last watch is removed.
- Show numeric Calendar weekdays and odd/even months by name, validate schedule
  times after column reordering, and hide the property error column when empty.
  See the [desktop release notes](docs/releases/desktop-parity.md).

## [0.2.28] - 2026-12-11

- On macOS, show Local Network guidance when a UDP send reports an unreachable
  host, and offer an explicit retry for reads and discovery.
- Require a selected priority cell before relinquishing on Mac. Keep commands
  tied to the original slot when columns move, and give priority values and
  Explorer column headings enough space to read.

- Fix partial BACnet/IPv4 discovery on Mac when devices send their I-Am replies
  to the subnet broadcast address.
- Bring the Windows eight-tab workspace to macOS, including the property and
  priority editors, graphical weekly schedules, calendar rules, snapshots,
  trend exports, and device management. See the [Mac preview notes](docs/releases/mac-workspace-preview.md).

## [0.2.27] - 2026-12-11

- Rebuild the bundled BACnet engines with the Go 1.27.5 security release for
  Windows x64 and both macOS preview architectures.

## [0.2.26] - 2026-12-09

- Fix Mac inventory reads that could fail when property updates arrived before
  the completed object list.
- Add separate Windows and Mac guides, document v0.2.25 validation, and check
  local documentation links in CI.

## [0.2.25] - 2026-12-04

- Show `null` for released command priorities and the device-reported value for
  occupied slots on Windows and macOS. The relinquish default shows its value
  without units, and unavailable reads remain distinct.
- Show unsent Windows priority edits below the grid. The Mac property inspector
  displays its priority values in a dedicated grid.

## [0.2.24] - 2026-12-03

- Recover device names and other readable properties when a controller rejects
  a whole multiple-property read with Unknown Property.
- Keep the Device object out of automatic Present Value reads. Windows hides
  the Present Value actions while the Device object is selected.
- Verify device-name changes by reading the saved value back after the write.

## [0.2.23] - 2026-11-28

- Carry forward the reviewed branch and release workflow, including conventional
  commit subjects, local hooks, repository checks and immutable release tags.
- Show readable BACnet choices, bit flags, object types, priorities and errors.
- Add readable labels to CSV and JSON exports and saved observations while
  retaining numeric selectors, raw observations and workspace compatibility.
- Label APDU types, range flags, device segmentation, and schedule and calendar
  selections. Keep actual readings, addresses, indexes and raw values intact.
- Carry forward the Windows disconnect and discovery recovery in 0.2.22.

## [0.2.22] - 2026-11-25

These changes are included in the public v0.2.23 download.

- Windows returns to Devices on disconnect and shows the last discovery results
  as offline. Connect and discover reconnects and starts a fresh scan.
- Offline Windows checks cover returning to the live device list, disconnecting
  from a device, and reconnecting from the Devices view.

## [0.2.21] - 2026-11-23

- Save priority arrays and relinquish defaults in commissioning baselines.
- Compare individual priority slots, NULL releases and default changes.
- Preserve legacy baselines, read errors, cancellation and device binding identity.
- Reuse the compiled 0.2.20 engine; Mac remains an untested preview.

## [0.2.20] - 2026-11-23

- Publish Apache-2.0 application source with the separately licensed compiled engine.
- Provide the Windows installer and untested Apple Silicon/Intel Mac desktop previews.
- Publish checksums, Windows screenshots and the product specification.
