# Go BACnet Workbench — product specification

**Released version covered:** 0.2.35

**Application source:** [v0.2.35 tag](https://github.com/cplymill/go-bacnet-workbench/tree/v0.2.35)

**Primary application:** Windows x64 desktop

**Additional distribution:** macOS desktop, Apple Silicon and Intel

This specification describes application behavior in the 0.2.35 source.
It separates available controls from tested platform behavior. A remote device must support and authorize a requested service
for that operation to succeed. This document is not a BTL certification, PICS,
claim of universal device compatibility, or specification of every capability in
the separately licensed Go BACnet Stack.

See the [0.2.29 desktop changes](releases/desktop-parity.md) and the [0.2.28 Mac validation notes](releases/mac-workspace-preview.md).

## Contents

1. [Product and architecture](#1-product-and-architecture)
2. [Platforms and installation](#2-platforms-and-installation)
3. [Connections and transports](#3-connections-and-transports)
4. [Discovery and navigation](#4-discovery-and-navigation)
5. [Object and property inspection](#5-object-and-property-inspection)
6. [Editing and command priorities](#6-editing-and-command-priorities)
7. [Schedules and calendars](#7-schedules-and-calendars)
8. [Watches, COV and trends](#8-watches-cov-and-trends)
9. [Snapshots, workspaces and exports](#9-snapshots-workspaces-and-exports)
10. [Events and log reads](#10-events-and-log-reads)
11. [Files and device management](#11-files-and-device-management)
12. [Diagnostics and operation reporting](#12-diagnostics-and-operation-reporting)
13. [Cancellation, recovery and data handling](#13-cancellation-recovery-and-data-handling)
14. [Resource limits](#14-resource-limits)
15. [Platform feature matrix](#15-platform-feature-matrix)
16. [Engine operation inventory](#16-engine-operation-inventory)
17. [Validation and boundaries](#17-validation-and-boundaries)
18. [Licensing and source availability](#18-licensing-and-source-availability)

## 1. Product and architecture

Go BACnet Workbench is an interactive desktop client for BACnet discovery,
inspection, troubleshooting and commissioning. Its Windows interface is C#/.NET
WPF. Its Mac preview uses C#/.NET and Avalonia. Both launch a separate local Go
engine and exchange request/response JSON and progress updates over inherited
standard-input/output pipes.

The engine uses the existing Go BACnet Stack for protocol behavior. Workbench
does not implement a second protocol stack, and its desktop control channel does
not expose an HTTP server. BACnet connections still open the network or serial
resources selected by the operator. One active link is owned by a connected
Workbench session; changing transports requires disconnecting first.

The application can discover, read and issue supported writes to remote devices.
It is not a replacement controller runtime, automation scheduler, always-running
historian, general BACnet server, router or BBMD administration product. Reading
router and BBMD information does not turn the application into those devices.

## 2. Platforms and installation

| Distribution | Package | Status |
| --- | --- | --- |
| Windows x64 | `GoBACnetWorkbench-0.2.35-x64.msi` | Primary Windows release |
| macOS Apple Silicon | `GoBACnetWorkbench-0.2.35-Mac-Apple-Silicon.dmg` | Apple Silicon disk image |
| macOS Intel | `GoBACnetWorkbench-0.2.35-Mac-Intel.dmg` | Intel disk image |

The Windows installer includes the .NET runtime and compiled engine, installs
per user under the user's local Programs directory, adds a Start Menu shortcut,
supports upgrades through the retained product upgrade identity, and supports
uninstall through Windows Apps. Installing Go or .NET separately is unnecessary
for the official standalone package. Serial adapter drivers and permission to
open the selected network/serial resources remain environment requirements.

Both Mac builds use **Go BACnet Workbench** for the application menu and window title.
Each Mac disk image includes an Applications shortcut and a self-contained
app with the interface, native libraries, engine and license notices. The bundle
declares macOS 14 as its minimum version; this is a packaging target, not a tested
compatibility result. The Mac packages have an ad hoc signature and have not
received Developer ID signing or notarization. macOS may
block opening them. Official packages cover Windows x64 and the two macOS
architectures listed above. Updates are downloaded and installed manually.

The published [release](https://github.com/cplymill/go-bacnet-workbench/releases/latest)
includes SHA-256 checksums for the three application downloads.
See the [Windows user guide](USER_GUIDE.md#install-or-update) and
[Mac installation guide](MAC_PREVIEW.md) for installation and update steps.

## 3. Connections and transports

The connection settings show fields for the selected transport. General controls
include local network number, request timeout and retry count. The engine
accepts a timeout of 100–30,000 milliseconds and 0–5 retries.

| Transport | Implemented connection settings and behavior |
| --- | --- |
| BACnet/IPv4 | Windows offers an interface picker and fills in the detected subnet broadcast. Mac pre-fills one detected interface when available and provides editable IPv4 bind and directed broadcast fields. |
| IPv4 foreign device | Optional BBMD endpoint and registration lifetime; UI lifetime 30–3,600 seconds |
| BACnet MS/TP | Serial port, baud rate, unused manager MAC, Max_Master and link network; confirmation of unused MAC and exclusive serial ownership before opening |
| BACnet/IPv6 | Explicit IPv6 bind address, multicast interface index and three-octet VMAC |
| BACnet Secure Connect | Primary hub URI, optional failover hub URI, six-octet VMAC, retained UUID, client certificate, private key and site CA files; hub name verification option |

MS/TP validates MAC 0–127, Max_Master at least the local MAC and at most 127,
and a nonzero link network. Windows offers 9,600, 19,200, 38,400, 57,600, 76,800
and 115,200 baud selections; actual acceptance depends on engine and adapter
support. The connection waits for token-ring participation or sole-manager
formation before discovery. Startup allows up to 60 seconds for MS/TP and up to
20 seconds for other links, subject to cancellation.

Secure Connect loads the selected credential pair and issuer store through the
shared stack APIs. Workbench does not issue certificates or provide a hub
management interface. The exposed IPv6 and SC connection paths do not establish
that those transports passed the stack's separate release-promotion gates or
that they work with every field installation. Physical Mac serial, IPv6 and SC sessions remain unverified. Apple Silicon IPv4 discovery and Device property reads have been exercised.

## 4. Discovery and navigation

- Broadcast discovery and directed discovery use Who-Is/I-Am through the selected
  link. An optional device-instance low/high range narrows the request; both
  bounds are required together.
- IPv4 directed targets accept `address:port`; a bare IPv4 address defaults to
  UDP port 47808. Directed MS/TP targets use hexadecimal MAC text.
- Remote-network selection supports local discovery, a selected remote network,
  or the global network setting. Directed-target and remote-broadcast modes are
  mutually exclusive.
- General discovery queries routers and collects reachable network information.
  Local Who-Is requests repeat during the scan. Names and discoveries arrive
  progressively rather than waiting for the entire scan to finish.
- Device records include device identifier/instance, name, address, route,
  vendor, maximum APDU, segmentation information and last-seen time. Router
  records include learned network numbers.
- Duplicate device instances retain separate address-qualified bindings rather
  than being merged into one target.
- Workbench groups discovered routed devices under routers. Selecting a device
  focuses the left pane on its objects. All devices returns to the live discovery
  list without disconnecting. Disconnect returns there with the last results
  marked offline and reopens connection settings. Connect and discover opens
  the selected connection and replaces the previous list with a fresh scan.
- Workbench displays the paged object list as it arrives and refreshes search as
  names and values are read. Its type filters include analog, binary, schedules,
  calendars, files and logs.

Both interfaces accept a discovery window of 5–120 seconds, defaulting to 30. The engine accepts 1–120 seconds. Triggering discovery again
replaces the active scan. Cancel retains discoveries already received.
Disconnect or closing also interrupts active discovery. On Windows, selecting
an object can interrupt background enrichment to load its properties.

## 5. Object and property inspection

The explorer presents object identity, type, name and available present value.
It understands abbreviated labels such as `AI:1`, `BI:6`, `AV:1`, `SCH:1` when
recognized by the label map, and numeric `type:instance` identities. Persisted
identities remain numeric. Unknown/proprietary numeric object types can be
addressed without pretending that they have a dedicated visual editor.

For a selected object, the inspector displays property identifier/name, reported
datatype, formatted value, errors and available editing guidance. The Windows
inspector also provides explicit access explanations and an expandable encoded
hex view. Property errors remain individual observations; an oversized property
does not need to hide every other property.

Property enumeration first attempts ReadPropertyMultiple with ALL. It can fall
back to Property_List and individual reads; older peers without Property_List
use a bounded common-property fallback. Object_List uses indexed/paged reads
instead of assuming that the complete list fits a single response. Selective
reads use bounded batches through the existing stack's remote-read owner.
When a whole multiple-property read returns Unknown Property, individual reads
can recover the properties the controller supports. Inventory skips automatic
Present Value reads for Device objects. Windows also hides the Device object's
Present Value action.

Windows advanced property controls accept standard names or proprietary numeric
property IDs and an optional array index. Read present value explicitly targets
the selected object's present-value property. On Mac these fields are under **Advanced tools**. Displaying an object type or
property does not guarantee that the remote peer implements it.

## 6. Editing and command priorities

### Property values

The application uses observed datatypes and shared edit policy to preflight a
write. Supported primitive values include text, boolean, signed/unsigned integer,
real/double, enumerated value, bit string, date, time, octet string, object
identifier and NULL where appropriate. Context supplies friendly choices for
supported properties such as boolean states, units and enumerations.

Windows provides dedicated controls for flags, dates/times, object references,
device/object instance numbers, recognized IPv4 address properties and supported
primitive lists. List editing preserves the existing element types and count.
Names can be entered as plain text. An instance-number edit preserves object
type. Device identifier changes update the application's bound identity from the
result. Mac also provides typed editors for supported properties.

Known read-only properties are protected. Conditional input overrides require
appropriate Out_Of_Service state. A successful read is not treated as permission
to write. Unsupported constructed values may be inspected or addressed through
available advanced controls, but are not represented as having a universal
point-and-click editor. The device remains the final authority on its writes.

Single-property Save preflights the target, datatype and relevant observed state,
sends one write, and reads the affected property back. Ordinary Save does not add
a second bulk-style confirmation. Refresh preserves an unsent selected-property
draft; navigation asks before discarding affected local editor changes.

### Commandable properties

Windows and Mac display the sixteen priority slots and relinquish default when
available. Each slot shows `null` when released and the reported value when
occupied. The relinquish default displays its value without units. Windows also
shows the effective present value. Operators can stage slot values below the
grid, write selected changes, relinquish one priority or relinquish all fifteen
operator priorities. A single edit sends directly. Sending multiple edits
requires confirmation. The application uses the reported present-value
type. **Priority 6 is visible for diagnosis but reserved against operator writes
and relinquishment.** Relinquish sends NULL at an explicit priority.

The Mac priority bar supports staged writes and selected-cell relinquishment.

Both desktops support selected-object bulk writes with exact targets and
priorities previewed before sending. Writes are independent, stop at the first
failure, and do not roll back earlier acknowledgments. Acknowledgment does not
prove that a commanded value becomes the effective present value: another
priority or device logic can prevail. After cancellation or timeout following
transmission, read back before deciding whether to retry.

## 7. Schedules and calendars

### Schedule objects

Workbench edits existing remote Schedule objects; it does not execute those
schedules itself. The structured Schedule editor handles:

- Seven daily schedules with typed time/value transitions.
- Timed blocks and copying a selected day to weekdays.
- Schedule_Default using the schedule's datatype context.
- Effective_Period start/end dates, including open bounds.
- Exception_Schedule entries with date patterns, date ranges, week/day recurrence
  or Calendar references, event priorities and time/value transitions.

Both desktops provide a seven-day block view with drag, move and resize,
exact transitions, exception rules and effective dates.

### Calendar objects

Both desktops provide a month view and a rule editor for dates, inclusive
ranges and recurring month/week/weekday rules.

### Saving structured values

Edits remain local until the operator requests a save and confirms its target
and content. The loaded device/object identity is retained. Before transmission,
the engine compares freshly read property bytes with the loaded baseline to
reject stale edits. It writes changed properties independently and reads back
acknowledged values. Partial-write failures report progress; there is no atomic
multi-property transaction or automatic rollback. Read errors on individual
schedule properties do not confer permission to replace unread values.

The adapter bounds each daily schedule and each exception's time/value list to
256 entries, an exception schedule to 256 entries and a Calendar date list to
1,024 entries.

## 8. Watches, COV and trends

Add an object present value or selected property/array element to a watch.
Both desktops support selected objects and individual property selectors. Watch identity
includes the device binding, object, property and optional array index.

- **Watch selected** waits for a pending inspection, then opens **Watch & trends**
  and selects the first requested point. Existing watches retain their history.
- Read watches on demand or poll at a 1–3,600 second interval.
- Poll cycles do not overlap; the next interval begins after a completed cycle.
- Subscribe to object-level COV and cancel the subscription. The UI requests
  unconfirmed notifications with a finite 120-second lifetime and renews while
  connected. Property coverage depends on what the device sends for that object;
  this is not a separate SubscribeCOVProperty interface.
- Watch state shows the most recent observation, update time and quality/error
  context. Samples record source and time.
- Numeric samples can be charted. Missing/non-numeric/error observations create
  gaps instead of an invented numeric value. The Mac chart renders the latest
  120 of the retained samples.
- Export watch history to CSV. Remove watches and cancel their subscriptions.

Polling and received COV updates preserve property editor selection and drafts.
Foreground actions can cancel and drain a read-only poll. Subscription renewal
is coordinated separately. History is a bounded in-memory record, not a durable
database or background recording service after the application exits.

## 9. Snapshots, workspaces and exports

A Quick baseline captures object names, present values, units, all sixteen priority
slots and relinquish defaults. Comparison reports changed individual priority
slots, including NULL releases, and default changes even if the effective value
is unchanged. It also identifies added/removed observations and read-error
changes. Older baselines remain readable; priority observations missing from them
are labeled Not captured rather than invented as historical values. See the
[priority baseline guide](PRIORITY_BASELINES.md). This is an observation comparison, not
a complete controller backup or a restore operation.

Full device walks the fresh object list and requests all properties for each
object. The existing property reader falls back to the advertised property list
or a limited common set. Unknown coverage is flagged. Unreadable properties
retain errors. Both desktops compare a baseline against live data or a second
standalone JSON file of the same mode and binding. CSV differences include
indexed selectors, readable values, original values, types, available raw bytes,
device binding and mode. Older snapshots default to Quick.

Version 1 JSON workspaces store connection configuration, watch definitions and
the captured baseline. Loading requires an offline session and does not connect,
join an MS/TP ring or restart live subscriptions. Rediscovery refreshes live
bindings. Sample history is not a workspace historian. Duplicate watch/baseline
selectors, unsupported versions and oversized imports are rejected.

| Data | Windows export | Mac export |
| --- | --- | --- |
| Workspace | JSON | JSON |
| Standalone baseline | JSON | JSON |
| Snapshot differences | CSV | CSV |
| Selected object's properties | CSV | CSV |
| Watch sample history | CSV | CSV |
| Activity | CSV | CSV |
| Diagnostics/results | JSON | JSON |
| Device property database | JSON | JSON |
| File content | Binary stream or base64 record-array JSON | Binary stream or base64 record-array JSON |

Property, watch and snapshot exports pair readable values and errors with
original data. Workspace and baseline JSON retain their existing format.
Readable labels are included within the file limit. The priority grid, saved
summaries and exports show `null` for released slots and plain values for
commands. Slot comparisons retain raw values and flag datatype-only changes.
A failed read remains a read error.

Local saves use a temporary file followed by replacement. CSV exporters escape
formula-leading values. Workspaces and exports can contain network addresses,
device names and site observations; they are ordinary local files, not an
encrypted vault. Windows retains selected SC credential **paths** in its profile,
not key contents. Mac clears the private-key path on workspace save. Management
passwords are not part of the workspace format. Both clear the persisted MS/TP
join-confirmation grant.

## 10. Events and log reads

Active-event information is retrieved through paged GetEventInformation. Results
include object, state, notification type, acknowledged transitions, event
priorities and transition timestamps. The operator chooses the transition to
acknowledge and supplies an acknowledgment source. AcknowledgeAlarm uses that
returned transition timestamp and a target-specific confirmation. This is a
manual event read/acknowledgment workflow, not a general alarm-notification
receiver or automatic alarm acknowledgment system.

ReadRange reads bounded list/log data **by position**, with starting position at
least 1 and count 1–256. Returned information includes item count, flags, optional
first sequence number, formatted value and encoded data. Both desktops provide selector and range controls.

Reading a Trend Log's remote buffer and plotting locally collected watch samples
are separate capabilities; neither promises complete historical recovery.

## 11. Files and device management

### BACnet File objects

The selected device's inventory supplies the File picker. Selecting a File in
Explorer also selects it for transfers. Details show reported size, type, access
method and read-only status when available. Check contents inspects up to 1,024
bytes of the first stream block or first record. Signature and text detection
are advisory. Downloads start at the specified offset. At EOF, stream downloads
suggest an editable filename based on signatures, valid text and consistent
comma-separated rows. A CSV type hint applies only to validated text. Unknown,
empty and nonzero-offset downloads default to .bin. Saving keeps the original
bytes, and canceling Save leaves existing files alone. Record files
use a JSON array of base64 record strings. Transfers use bounded blocks and check
that reads advance and returned offsets match the requested offsets.

Upload preflights the File object's observed Read_Only/access-method information
and requires target confirmation. An unknown access policy may still require
an explicit remote service attempt with the selected mode. Upload overwrites from its
starting position and **does not truncate trailing remote data**. It is not
atomic: acknowledged blocks remain written after interruption. Download and
compare to verify an upload's final content. Transferring a File object does not
constitute a device-independent firmware update or backup/restore facility.

### Object management

- Create an object with an exact identifier or request a device-assigned instance
  for a selected numeric object type.
- Supply up to 64 typed initial property values as JSON.
- Delete the specified object ID following target-specific confirmation.
- Export a device's object property database as JSON, reading objects in turn
  within an overall size limit and retaining property errors in results.

Object creation is a request to the remote peer. A numeric type selection does
not mean that the peer can create that type. There is no general object-copy or
database-import/restore workflow.

### Device services

**Files & device** groups the following whole-device actions separately from transfers.

- Send UTC time synchronization to the selected target. This unconfirmed BACnet
  service has no remote success acknowledgment; a successful send does not prove
  that the device clock changed.
- Request warm or cold ReinitializeDevice with an optional device password.
- Request DeviceCommunicationControl **Enable** or **Disable Initiation** with a
  selected duration and optional device password. Disable-all-communications is
  not offered by the adapter.

Changing actions present target-specific confirmation. Device implementation,
password policy and access controls determine whether a request succeeds.

## 12. Diagnostics and operation reporting

Diagnostics exposes application and network counters, plus transport-specific
counters where the engine supplies them. Other tools include router discovery,
read-only BBMD broadcast-distribution and foreign-device table inspection, and
received APDU metadata with observation/drop counts. BBMD inspection does not
write a BDT or configure another device's registrations. Received metadata is
not a promiscuous wire capture or a PCAP export facility.

An activity list records operation, target, time and result. Windows operation
alerts translate recognized errors, rejects, aborts and timeouts into readable
guidance while retaining technical reason/code/invoke-ID context. Unsupported
service guidance is provided for COV, event reads and ReadRange. Unknown errors
remain unknown rather than being assigned a guessed cause. An unsupported
service does not by itself force a disconnect or application-level retry.
Mac displays expandable technical details and offers an explicit read retry for a local UDP send failure.

## 13. Cancellation, recovery and data handling

The interface coordinates one foreground operation with monitoring work. The
engine admits one ordinary request at a time and handles cancellation control
separately. Search replacement, Cancel operation, Disconnect and close share the
owned engine lifecycle rather than leaving abandoned background searches.

The client bounds cancellation/control completion to approximately three
seconds. If its owned child stops responding or acknowledges cancellation
without settling the active operation, it closes that child and fails pending
calls. Reconnect can create a fresh engine. Observations and applicable local
drafts are retained for recovery. Shutdown also bounds unresponsive subscription
cleanup; any subscription not canceled remotely must expire by its finite
lifetime. No claim is made that stopping a local operation reverses a request
already accepted by a device.

The engine channel is local stdio, with bounded request/response sizes and strict
request decoding. Credentials selected for SC are read from local files; private
key contents are not embedded in workspace exports. Network access, encrypted
transport choice, local file permissions and authorization to control equipment
remain operator/environment responsibilities. The application does not add user
accounts, role management or an independent authorization server.

## 14. Resource limits

These are application guards, not guaranteed device capacity or performance.
Smaller peer/APDU/transport limits and errors can stop an operation earlier.

| Resource | Implemented bound |
| --- | --- |
| Connected links per session | 1 |
| Ordinary active engine requests | 1; cancellation is handled separately |
| Engine ordinary request context | 3 minutes; client wait guard 195 seconds |
| Cancellation/control wait | Approximately 3 seconds |
| IPC request / response | 1 MiB request; 32 MiB response |
| Discovered address-qualified bindings | 1,024 |
| Objects in an inventory | 10,000 |
| Selective read selectors / accumulated value data | 30,000 / 4 MiB |
| Watches / retained samples per watch | 64 / 1,000 |
| Poll interval | 1–3,600 seconds |
| UI COV subscription lifetime | 120 seconds, renewed while connected |
| Engine COV lifetime argument | 0–3,600 seconds; 0 cancels |
| Buffered COV notifications | 256; dropped/lost observations counted |
| Received APDU metadata rows | 1,000 |
| Activity rows | 1,000 |
| Workspace/baseline input files | 16 MiB |
| Workspace baseline observations | 50,000 |
| File transfer data / device export data | 16 MiB application guard |
| File records per individual engine service call | At most 64; desktop loops normally use smaller requests |
| Active-event traversal | At most 64 advancing pages; per-page decoder bound 1,024 summaries |
| ReadRange items requested per call | 1–256, starting position at least 1 |
| Initial properties for CreateObject | 64 |
| Weekly transitions per day / exception time values | 256 / 256 |
| Schedule exceptions / Calendar entries | 256 / 1,024 |
| Offline selector normalization request | 64 selectors |

## 15. Platform feature matrix

Both interfaces expose Explorer, Watch & trends, Snapshots, Events, Object
management, Files & device, Diagnostics and Activity. They share the workspace
and baseline formats. See the [Mac workspace validation](releases/mac-workspace-preview.md)
for the controls exercised with synthetic devices and the live IPv4 read check.

| Platform | Runtime evidence |
| --- | --- |
| Windows x64 | WPF reference, eight-page fixture audit and live IPv4 Device reads |
| Apple Silicon | Native window, eight-page fixture audit, live IPv4 discovery and Device reads |
| Intel Mac | Native page renders and offline desktop checks on an Intel macOS runner |


## 16. Engine operation inventory

These names identify the application's local stdio adapter operations. They are
documented to make capability coverage auditable, not to grant a standalone SDK
license or advertise an internet-facing API. The adapter validates arguments;
many operations require a live discovered device binding and confirmation.

| Operation | Purpose |
| --- | --- |
| `system` | Enumerate local IPv4 interfaces/profiles, serial ports and engine version |
| `unit-choices` | Return engineering-unit choices for editors |
| `normalize` | Validate/canonicalize object/property/array selectors offline |
| `connect` | Open the selected transport and await readiness |
| `disconnect` | Release the current link and worker ownership |
| `cancel` | Cancel active request processing without waiting behind that request |
| `discover` | Discover devices with directed/range/network options and progress |
| `devices` | Return currently observed device/router bindings |
| `status` | Read application/network/available transport counters |
| `routers` | Query router/network information |
| `bbmd` | Read BDT/FDT information from a selected BBMD |
| `traffic` | Return bounded received APDU metadata and counters |
| `notifications` | Read buffered COV observations after a sequence cursor |
| `inventory` | Read object inventory and name/present-value/unit enrichment |
| `object-list` | Enumerate objects with progressive page results |
| `properties` | Inspect properties of a selected object with fallbacks |
| `read` | Read selected object/property/array selectors |
| `write` | Write a typed selected property, optionally at an explicit priority |
| `subscribe` | Subscribe to object COV or cancel a subscription |
| `events` | Retrieve paged active-event information |
| `range` | Read a bounded property/list range by position |
| `file-read` | Read a block of a stream/record File object |
| `file-write` | Write a block of a stream/record File object |
| `acknowledge` | Acknowledge an exact returned event transition |
| `time-sync` | Send UTC time synchronization |
| `restart` | Request warm/cold device reinitialization |
| `create-object` | Request exact or device-allocated object creation |
| `delete-object` | Request object deletion |
| `communication-control` | Enable communication or disable initiation |
| `schedule-read` | Read structured weekly/default/exception/effective-period values |
| `schedule-write` | Save changed schedule properties with fresh-value conflict checks |
| `calendar-read` | Read structured Calendar date-list rules |
| `calendar-write` | Save Calendar date-list rules with a fresh-value conflict check |

## 17. Validation and boundaries

The [v0.2.35 release notes](https://github.com/cplymill/go-bacnet-workbench/releases/tag/v0.2.35) record the source revision,
package checks and validation limits.
Fixtures cover snapshot round trips, discovery and disconnect recovery,
cancellation, editor drafts, readback and polling/COV coordination.
The [v0.2.20](releases/0.2.20.json), [v0.2.21](releases/0.2.21.json), and
[v0.2.25](releases/0.2.25.json) records
describe those historical packages and checks.

The published screenshot shows the installed Windows v0.2.19 application
reading a real device. It records the behavior of that version and workflow.

![Actual Windows application reading a remote object's properties](images/windows-explorer.png)

Apple Silicon runtime checks used the native interface and compiled engine. Physical serial, IPv6 and Secure Connect qualification remains open.

No additional controller writes, firmware installation, lab reconfiguration or
protocol qualification was performed to write this documentation. Inspection and
file/export tools preserve observed errors; a complete-looking view does not
guarantee that a device returned all requested information.

### Source map

- [Windows UI and workflows](../desktop/BACnetExplorer/MainWindow.xaml),
  [foreground/monitoring/workspace owner](../desktop/BACnetExplorer/MainWindow.xaml.cs),
  [priority tools](../desktop/BACnetExplorer/MainWindow.Priority.cs),
  [management/file tools](../desktop/BACnetExplorer/MainWindow.Tools.cs).
- [Shared snapshot capture and comparison](../desktop/BACnetExplorer/Snapshot.cs).
- [Shared IPC client](../desktop/BACnetExplorer/EngineClient.cs),
  [edit policy](../desktop/BACnetExplorer/PropertyEditPolicy.cs),
  [value editors](../desktop/BACnetExplorer/PropertyValueEditor.cs).
- The [Mac workspace](../desktop/CrossPlatform/MainWindow.axaml) and its [event handlers](../desktop/CrossPlatform/MainWindow.axaml.cs) implement the eight-tab interface.
- [Adapter dispatch and read/write behavior](../cmd/bacnet-explorer-engine/backend.go),
  [request lifecycle](../cmd/bacnet-explorer-engine/main.go),
  [management/file services](../cmd/bacnet-explorer-engine/tools.go),
  [schedule adapter](../cmd/bacnet-explorer-engine/schedule.go),
  [calendar adapter](../cmd/bacnet-explorer-engine/calendar.go),
  [IPv6/SC connections](../cmd/bacnet-explorer-engine/transports.go).
- [Windows fixture checks](../desktop/checks/Program.cs) and
  [cross-platform headless checks](../desktop/CrossPlatform.Checks/Program.cs).

## 18. Licensing and source availability

Application source, including the stdio adapter, is published under
[Apache License 2.0](../LICENSE.txt). Apache permits commercial use and includes
warranty/liability terms. The proprietary Go BACnet Stack implementation source
is excluded from this repository and its history.

The compiled stack is embedded in `bacnet-explorer-engine` inside the Windows
installer and Mac archives. It is governed by the separate
[engine binary license](../ENGINE-LICENSE.txt), which permits use with Workbench
and redistribution of the unmodified engine with Workbench, subject to its terms.
It does not grant general SDK or other-product integration rights. Compiling the
stack does not make reverse engineering impossible. Third-party components
retain their own license notices.

Contributors can build the interface using a supplied official engine without
receiving stack source. Rebuilding the Go adapter requires a separately licensed
stack development dependency. See [build instructions](../README.md#building-the-application-interface)
and [NOTICE](../NOTICE).
