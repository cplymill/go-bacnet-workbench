# macOS workspace in v0.2.28

The Mac interface now follows the Windows v0.2.27 workspace. The device tree,
connection controls, and status line stay visible as you switch between the eight tabs.

| Tab | Workflows |
| --- | --- |
| Explorer | Browse objects, inspect and edit properties, stage priority changes, preview bulk writes, edit weekly schedules and calendar rules |
| Watch & trends | Read, poll, subscribe to changes, inspect trends, and export samples |
| Snapshots | Capture, save, open, and compare baselines and export differences |
| Events | Read active events and acknowledge a selected event |
| Object management | Create and delete objects, export the device database, and request communication control |
| Files & device | Transfer files, set time, and request device operations |
| Diagnostics | Read counters, routing information, and BACnet log ranges |
| Activity | Review and export the operation history |

The app uses native Mac file pickers. Existing workspace and baseline files use
the shared models. A saved connection omits its private key and MS/TP join grant.
The adapter now listens on the selected UDP port for unicast and subnet-broadcast
I-Am replies on macOS. It keeps the selected IPv4 address as its advertised
identity. The compiled engine retains its existing license.

## Validation

Apple Silicon validation covered native rendering of all eight offline pages,
the monitor and inventory fixtures, shared snapshot compatibility tests, and IPC
with the released Mac engine. The inventory fixture populated 10,000 objects
and 30,000 properties. The engine completed 30 system requests and 800 batches
of 64 selectors under the desktop memory guard.

The Mac editor fixture exercised weekly blocks, weekday copies, canceled saves,
recurring calendar rules, confirmed writes, and readback. A local Apple Silicon
bundle launched with its matching engine and passed strict ad hoc signature verification.
The packaged Mac engine discovered an independent BACnet/IP simulator over
loopback, read its object list and present value, commanded a synthetic point at
priority 8, received its change-of-value notification, unsubscribed, read the change
back, relinquished the point, and verified the fallback value.

A populated eight-page audit exercised actual Mac controls with a synthetic
engine, including bulk writes, reserved priorities, COV, polling, baseline
differences, event acknowledgment, object management, stream and record
transfers, diagnostics and exports. It also exercised schedule exceptions,
effective dates, calendar ranges and workspace reload. The harness supplied
temporary file paths to the picker interface. Windows WPF ran a separate
eight-page audit. On one authorized live IPv4 controller, both engines read
the Device name and returned 22 Device properties without errors. The running
Mac app confirmed the same count using **Refresh properties**.

macOS can reject the first UDP request while its Local Network prompt is open.
Workbench now explains that error and offers **Retry read** on supported
read-only actions. Finish the system prompt first. The original socket error
is available under **Technical details**. On the priority bar, **Relinquish
selected** requires a selected cell. Moving a column preserves its slot number.

Windows v0.2.27 supplied the eight-page visual reference and separate simulator
results. Native rendering, text metrics, system dialogs, and display sizes vary
between WPF and Avalonia. Intel macOS, physical MS/TP, IPv6 and BACnet/SC sessions, keyboard-only
coverage and a pixel-for-pixel comparison remain unverified.

To reproduce the page renders, run the checks project with
`--render-pages <directory>` for a fixed 1530 × 850 client or
`--render-native-pages <directory>` on a Mac with a display. Both use synthetic
offline state. Passing the compiled engine path runs the IPC checks as well.
