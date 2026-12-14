# Priority baselines

## Windows and Mac workflow

1. In Explorer, select the device in its known-good commissioning state. Open
   **Snapshots** and verify the device, address and route above the controls.
2. Choose **Quick** for object names, present values, units, priority arrays and
   relinquish defaults. It asks every inventoried object for both command
   properties, so unsupported-property errors are common on other objects.
   Choose **Full device** to read the properties exposed by every inventoried
   object, including vendor properties. Both modes are read-only.
3. Choose **Capture baseline**. Review object, observation and read-error counts.
   Full device tries all properties, then advertised properties where supported.
   A limited enumeration means the device required a fallback to common reads.
   Save the JSON to review individual failures. A read error never means NULL.
4. **Save baseline** writes a standalone JSON file. **Save workspace** includes
   that baseline with connection details and watches. Keep separate files for
   separate commissioning visits.
5. Load the original baseline. **Compare live** reads the same device using the
   baseline mode. **Compare file…** accepts a second standalone baseline even
   while offline. Both require the same device binding and mode. The mode picker
   affects the next capture only.
6. **Export differences** writes CSV. The existing Live columns hold the second
   observation for either source. The CSV also includes types, encoded values
   where available, device binding and capture mode. Missing selectors under
   limited enumeration are marked **Not captured**. Full snapshots compare
   properties, including encoded changes that share the same display text.
   They do not download the contents of File objects or back up firmware.

Changed slots appear separately. For example, the raw **Baseline** and **Live**
columns in the Windows CSV can look like this:

| Object | Property | Baseline | Live | Change |
| --- | --- | --- | --- | --- |
| AV:1 | priority-array[8] | null | 12.5 | Changed |
| AV:1 | priority-array[16] | 3 | null | Changed |
| AV:1 | relinquish-default | 5 | 6 | Changed |

Here priority 8 was overridden and priority 16 was released. A priority change
can be reported even when the effective present value stays the same. Priority 6
is captured and compared for diagnosis; operator write restrictions are unchanged.
Saved files and reports show each priority as `null` or its observed value,
matching the priority grid. A comparison marks datatype-only changes and
includes the original datatypes in the raw values when available.

## Compatibility and limits

Existing baseline/workspace JSON remains readable and the workspace version stays
1. An old baseline has no historical priority observations: those comparisons
show **Not captured**, rather than claiming an override was added. Capture a new
known-good baseline to establish priority history. New snapshots may contain up
to 50,000 observations; 0.2.20 retains its older 30,000-observation loading guard.

Comparison requires the original device binding, including address/route identity.
An address or device-instance change can require a new baseline. A read error,
unsupported property or malformed array remains explicit; it is never expanded
into sixteen released slots. Snapshot capture is sequential and can span many
requests: it is not an atomic view of a changing controller.

Both modes allow up to 10,000 inventory objects, 50,000 unique observations and
16 MiB per saved file. Quick adds priority reads in batches of up to 128 objects
and limits value data to 4 MiB. Full device reads objects in sequence and can
take considerably longer. Canceling capture, losing a response or exceeding a
limit keeps the previous baseline. Individual property errors remain observations
and are compared when their state changes.

This feature does not clear overrides or change device values automatically.
Review any differences before using the existing explicit write/relinquish tools.
