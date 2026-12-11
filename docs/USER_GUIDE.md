# Workbench user guide

These steps describe the Windows v0.2.31 release. The [Mac installation guide](MAC_PREVIEW.md)
covers its different controls. The [product specification](SPECIFICATION.md) lists
supported transports, feature differences and limits.

## Install or update

Download and run the Windows x64 MSI from [GitHub Releases](https://github.com/cplymill/go-bacnet-workbench/releases/latest).
The MSI installs Workbench for the current user and includes the runtime and
compiled engine. To upgrade, close Workbench and run the newer MSI. Workbench
currently requires a manual download and install.

Select **About** beside **Open workspace** to check the installed version,
platform and licensing details. You can do this while offline.

## Connect and find points

1. Open connection settings and choose your BACnet transport. For IPv4, select
   an **IPv4 bind** address on the intended network. Selecting a detected
   address fills in **Directed broadcast**.
2. Choose **Connect** or **Connect and discover**. In discovery options, a
   directed IPv4 target can be entered as an address or an address and port.
   A bare address uses UDP port 47808. Leave the target empty for broadcast
   discovery. **Cancel operation** keeps the devices already found.
3. Select a device, then select a point in the left-hand list to see its
   properties. **All devices** returns to the device list. **Disconnect**
   returns there with the last results visible offline. Use **Connect and
   discover** to start a fresh scan.

## Read and edit properties

Select **Refresh properties** for a fresh read. The property table shows the
reported value, its datatype, access information and any read error. Select
**Edit** and then **Save change** to request a supported write. Workbench reads
back the result, and the device decides whether to accept the write. Device name
is editable when the controller allows it.

Commandable points show **PV1–PV16** and **RD** above the properties. A released
slot displays `null`. An occupied slot displays the device-reported value. RD is
the relinquish default. Unsent edits appear below the grid. **Write changes…**
sends one edit directly and shows a confirmation preview for multiple edits.
PV6 is shown for diagnosis and is reserved against operator writes.

Selecting a Schedule or Calendar object opens its visual editor. **All
properties** opens the property table. Use **Schedule view** or **Calendar
view** to return to the visual editor.

## Watch and trend values

1. In **Explorer**, highlight one or more point rows in the left-hand list.
   Choose **Watch selected** even if the point is still loading. Workbench waits
   for the read to finish and adds each selected point’s **Present Value**.
2. **Watch & trends** opens with the first selected watch highlighted. Selecting
   an existing watch again leaves its sample history intact.
3. Choose **Read now** for one sample or **Start polling** for repeated readings
   at **Interval (s)**. Select a watch row to see its numeric trend. **Subscribe
   COV** requests change notifications from devices that support them.
4. Choose **Export history** to save the retained samples as CSV. **Save
   workspace** stores watch definitions and the captured baseline. Export the
   sample history separately if you need to keep it.

Use **Advanced tools → Add watch** in the property editor to watch a specific
property or array item. Watching performs reads and subscriptions, with no
device value changes.

## Save and compare snapshots

1. With the intended device selected, open **Snapshots** and choose **Capture
   baseline**. Capture reads observed object values, all 16 priority slots on
   supported points, and relinquish defaults. Review the reported read errors.
2. Choose **Save baseline** for a standalone JSON file or **Save workspace** to
   include the baseline alongside connection settings and watches.
3. To compare later, load the baseline, select the same device binding, and
   choose **Compare live**. **Export differences** saves the changed observations
   as CSV. Use **Activity → Export properties** for the current property rows.

The [priority baseline guide](PRIORITY_BASELINES.md) explains readable and raw
values in exports, older baselines, and how unavailable reads are represented.

## Other workflows

**Events** reads active event information. **Diagnostics** provides connection
counters, router discovery, BBMD table inspection, received APDU metadata and
list/log range reads. **Object management** and **Files & device** contain the
device-changing actions, each with a target review. See the
[product specification](SPECIFICATION.md) for the behavior and limits of those
operations.
