# Workbench user guide

These steps describe the Windows v0.2.34 release. The [Mac installation guide](MAC_PREVIEW.md)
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

1. In **Snapshots**, check the selected device and choose **Quick** for
   names, values, units, all 16 priority slots and defaults, or **Full device**
   for every discoverable property on every object. Choose **Capture baseline**.
   Review any read errors and limited enumeration warnings.
2. **Save baseline** saves JSON. **Save workspace** includes the baseline with
   connection settings and watches. Save before replacing a known-good baseline.
3. Load the baseline and use **Compare live** to repeat its capture mode or
   **Compare file…** to compare a second saved baseline offline. Use the same
   device, address, route and mode. **Export differences** saves the results as CSV.

The [priority baseline guide](PRIORITY_BASELINES.md) explains readable and raw
values in exports, older baselines, and how unavailable reads are represented.

## Choose a file

In **Files & device**, pick a named File object in the current device inventory.
You can also select it in Explorer first. **Refresh details** reads the reported
byte count, type, access method and read-only flag. An unavailable size is
different from zero bytes. **Check contents** reads from the beginning without
changing the transfer offset. Treat its result as a hint, especially for mixed
or proprietary formats.

Choose **Download file…** and use start byte zero for the whole file. Workbench
reads the stream before opening Save and suggests an extension from the bytes.
It recognizes text, CSV, PDF, ZIP, gzip, PNG, JPEG and GIF. A reported CSV type
also helps identify text with only one row. Unknown, empty and partial streams
default to `.bin`. You can change the name in Save. The original bytes are
preserved. Record mode keeps record boundaries in Base64 JSON. Uploads
overwrite from the specified position and leave any trailing bytes in place.

## Which selection does each tab use?

| Tab | Scope |
| --- | --- |
| Explorer | The selected object and its properties on the selected device |
| Watch & trends | Saved watch targets, which can span devices |
| Snapshots | Whole selected device for capture and live comparison, saved files for offline comparison |
| Events | Selected device for reads, selected event and transition for acknowledgement |
| Object management | Explicit object ID or device allocation for creation, exact ID for deletion, entire device for database export |
| Files & device | Chosen File object for transfers, entire device for UTC, restart and communication control |
| Diagnostics | Connection for counters and traffic, Explorer property for range reads |
| Activity | Session history and the current property export |

For example, on a simulator that supports dynamic objects, create a temporary
Analog Value with a device-allocated instance to test a dashboard binding.
Verify its name and value in Explorer. Remove the test binding and delete the
temporary object by its assigned ID when finished. A device can reject creation
or deletion. Check the target in the confirmation dialog.

See the
[product specification](SPECIFICATION.md) for the behavior and limits of those
operations.
