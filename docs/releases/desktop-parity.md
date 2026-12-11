# Desktop changes for the next release

## Connections

Both desktops ask you to confirm the serial port, baud rate and unused
manager MAC before joining an MS/TP trunk. Declining leaves the port closed.
On Mac, returning to All devices and rediscovering no longer causes an index
error when you refresh the object list.

## Explorer

On Mac, the object type selector and read-only grids give text more room.
Hover over a shortened grid value to read the full text.

Windows now keeps each priority tied to its original slot when you move a
column. On either desktop, pressing Escape while editing a priority restores
the summary of previously staged changes. The property grid makes room for
edits by hiding the error column until a read reports an error.

Calendar rules show weekday names and odd or even months for numeric codes.
Moving the time column in the schedule editor keeps its time validation active.

The Logs filter includes Trend Log, Event Log and Trend Log Multiple. Only
successful reads contribute to the counts of names and present values.
Invalid array indices and discovery limits now show the accepted range.
Date-time previews show the weekday name while preserving the numeric code
for editing. The octet-string editor explains how to enter hexadecimal bytes.
Record uploads identify the first invalid Base64 entry before sending a block.

## Watch and object management

Select a point before using Watch selected. Read now and Start polling become
available when the first watch is added. Removing the last watch stops polling.
You can stop an active poll even if the interval field is empty.

Exporting a database leaves Explorer unchanged. Creating or deleting an object
refreshes the list while retaining observations and selections for objects
that remain. Deleting the inspected object clears its editor after acknowledgment.
Use Read names & values to request fresh observations.

Activity records a declined command as canceled. Canceling a restart or
communication control request also clears the password field.
Canceling a file picker also records a cancellation. When the engine exits,
the desktop retains any final response it already received.

You can open an empty Calendar date list or Schedule exception list from
the property inspector after a successful read. Failed reads remain unavailable.
