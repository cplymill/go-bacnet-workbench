using System.IO;
using System.Text.Json;

namespace BACnetExplorer;

// Shared desktop snapshot owner. All BACnet reads remain in the existing engine.
internal static class Snapshot
{
    public const int MaximumObservations = 50000;
    public const int MaximumFileBytes = 16 * 1024 * 1024;

    public static bool IsFull(IReadOnlyList<PropertyRow> rows) => rows.Count > 0 && rows[0].FullSnapshot;
    public static string Mode(IReadOnlyList<PropertyRow> rows) => IsFull(rows) ? "Full device" : "Quick";

    public static async Task<List<PropertyRow>> CaptureFull(EngineClient engine, string device,
        Func<bool> canceled, Action<int, int> progress)
    {
        void CheckCanceled()
        {
            if (canceled())
                throw new OperationCanceledException("Full snapshot canceled. Previous baseline retained.");
        }

        CheckCanceled();
        var inventory = await engine.Call("object-list", new
        {
            device
        });
        var ids = inventory.GetProperty("objects").EnumerateArray()
            .Select(item => item.GetProperty("object").GetString()).ToArray();
        if (ids.Length is 0 or > 10000 || ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct().Count() != ids.Length)
            throw new InvalidDataException("Full snapshot requires a complete, unique object inventory.");

        var rows = new List<PropertyRow>();
        long bytes = 2;
        for (var index = 0; index < ids.Length; index++)
        {
            CheckCanceled();
            progress(index + 1, ids.Length);
            var id = ids[index];
            var result = await engine.Call("properties", new
            {
                device,
                @object = id
            });
            CheckCanceled();
            var properties = result.GetProperty("rows").Deserialize<List<PropertyRow>>(EngineClient.Json);
            if (properties == null || properties.Count == 0 ||
                properties.Any(row => row == null || row.Device != device || row.Object != id))
                throw new InvalidDataException($"Incomplete or mismatched property results for {id}. Previous baseline retained.");
            if (rows.Count + properties.Count > MaximumObservations)
                throw new InvalidDataException("Full snapshot exceeds 50,000 observations. Try Quick instead.");

            // Older peers may support neither ALL nor a readable Property_List.
            var limited = result.TryGetProperty("fallbackReason", out _) &&
                !properties.Any(row => row.Property == "property-list" && row.Error.Length == 0);
            foreach (var row in properties)
            {
                row.FullSnapshot = true;
                row.LimitedEnumeration = limited;
                CheckPriority(row);
            }
            bytes += JsonSerializer.SerializeToUtf8Bytes(properties, EngineClient.Json).Length - 1;
            if (bytes - 1 > MaximumFileBytes)
                throw new InvalidDataException("Full snapshot exceeds 16 MiB. Try Quick instead.");
            rows.AddRange(properties);
        }
        Validate(rows);
        CheckCanceled();
        return rows;
    }

    private static void CheckPriority(PropertyRow row)
    {
        if (row.Property == "priority-array" && row.Index == null && row.Error.Length == 0 && row.Elements.Length != 16)
            row.Error = "Priority array did not return sixteen decodable slots.";
    }

    public static async Task<List<PropertyRow>> Capture(
        EngineClient engine, string device, JsonElement inventory, Func<bool> canceled)
    {
        if (inventory.TryGetProperty("enrichmentError", out var error))
            throw new IOException("Snapshot incomplete: " + error.GetString());
        var rows = inventory.GetProperty("enrichment").GetProperty("rows")
            .Deserialize<List<PropertyRow>>(EngineClient.Json)
            ?? throw new InvalidDataException("Snapshot observations are missing.");
        var objects = inventory.GetProperty("objects").EnumerateArray()
            .Select(item => item.GetProperty("object").GetString()
                ?? throw new InvalidDataException("Snapshot object identity is missing."))
            .ToArray();
        if (objects.Length > 10000 || objects.Distinct().Count() != objects.Length)
            throw new InvalidDataException("Snapshot object inventory is invalid.");
        // Keep normal inventory enrichment fast; priority reads happen only for snapshots.
        long valueBytes = rows.Sum(row => (long)row.Raw.Length / 2);
        foreach (var batch in objects.Chunk(128))
        {
            if (canceled())
                throw new OperationCanceledException("Snapshot canceled; previous baseline retained.");
            var selections = batch.SelectMany(id => new[] {
                new { @object = id, property = "priority-array" },
                new { @object = id, property = "relinquish-default" }
            }).ToArray();
            var result = await engine.Call("read", new
            {
                device,
                selections
            });
            var observations = result.GetProperty("rows").Deserialize<List<PropertyRow>>(EngineClient.Json)
                ?? throw new InvalidDataException("Snapshot priority results are missing.");
            var expected = selections.Select(item => $"{device}|{item.@object}|{item.property}|").ToHashSet();
            if (observations.Count != expected.Count || observations.Any(row => !expected.Remove(row.Identity)) || expected.Count != 0)
                throw new InvalidDataException("Snapshot priority results are incomplete or contain unexpected selectors.");
            foreach (var row in observations)
            {
                valueBytes += row.Raw.Length / 2;
                if (valueBytes > 4 * 1024 * 1024)
                    throw new InvalidDataException("Snapshot values exceed 4 MiB.");
                // Unsupported properties stay explicit error observations, never empty/released slots.
                CheckPriority(row);
                rows.Add(row);
            }
        }
        if (canceled())
            throw new OperationCanceledException("Snapshot canceled; previous baseline retained.");
        Validate(rows);
        if (JsonSerializer.SerializeToUtf8Bytes(rows, EngineClient.Json).Length > MaximumFileBytes)
            throw new InvalidDataException("Snapshot exceeds the 16 MiB baseline file limit.");
        return rows;
    }

    public static void Validate(IReadOnlyList<PropertyRow> rows)
    {
        if (rows.Any(r => r == null || string.IsNullOrWhiteSpace(r.Device) || string.IsNullOrWhiteSpace(r.Object)
            || string.IsNullOrWhiteSpace(r.Property) || r.Error == null || r.Raw == null || r.Value == null
            || r.Type == null || r.Elements == null || r.ArrayTypes == null))
            throw new InvalidDataException("Invalid baseline observation.");
        if (rows.Any(r => r.FullSnapshot != IsFull(rows) || r.Device != rows[0].Device))
            throw new InvalidDataException("A baseline must use one capture mode and one device binding.");
        if (rows.Count > MaximumObservations || rows.Select(row => row.Identity).Distinct().Count() != rows.Count)
            throw new InvalidDataException("Baseline exceeds limits or contains duplicate selectors.");
    }

    public static bool HasPriorities(IEnumerable<PropertyRow> rows) => rows.Any(row => row.Property == "priority-array");

    public static List<Difference> Compare(IReadOnlyList<PropertyRow> baseline, IReadOnlyList<PropertyRow> live)
    {
        Validate(baseline);
        Validate(live);
        if (live.Count == 0 || baseline.Count == 0)
            throw new InvalidOperationException("Both snapshots must contain observations.");
        if (IsFull(baseline) != IsFull(live))
            throw new InvalidOperationException("Compare two Quick snapshots or two Full device snapshots.");
        // Bindings include address/route. Never compare one device's overrides against another device.
        var devices = baseline.Select(row => row.Device).Distinct().ToArray();
        if (devices.Length != 1 || live.Any(row => row.Device != devices[0]))
            throw new InvalidOperationException("Baseline belongs to a different device binding. Select its original device or capture a new baseline.");
        var baselineContext = baseline.ToLookup(row => row.Object);
        var liveContext = live.ToLookup(row => row.Object);
        var before = baseline.ToDictionary(row => row.Identity);
        var after = live.ToDictionary(row => row.Identity);
        var limitedBefore = baseline.Where(r => r.LimitedEnumeration).Select(r => r.Object).ToHashSet();
        var limitedAfter = live.Where(r => r.LimitedEnumeration).Select(r => r.Object).ToHashSet();
        var oldObjects = baseline.Select(row => row.Object).ToHashSet();
        var differences = new List<Difference>();
        foreach (var key in before.Keys.Union(after.Keys))
        {
            before.TryGetValue(key, out var old);
            after.TryGetValue(key, out var current);
            var row = current ?? old!;
            if (old != null && current != null && old.Raw == current.Raw && old.Error == current.Error
                && old.Type == current.Type && (old.Raw.Length > 0 || old.Value == current.Value)
                && (row.Property != "priority-array" || old.Elements.SequenceEqual(current.Elements)
                    && (old.ArrayTypes.Length != 16 || current.ArrayTypes.Length != 16 || old.ArrayTypes.SequenceEqual(current.ArrayTypes))))
                continue;
            if (row.Property == "priority-array" && row.Index == null && old is { Error.Length: 0, Elements.Length: 16 }
                && current is { Error.Length: 0, Elements.Length: 16 })
            {
                var changed = false;
                for (var index = 0; index < 16; index++)
                {
                    var typesKnown = old.ArrayTypes.Length == 16 && current.ArrayTypes.Length == 16;
                    var typeChanged = typesKnown && old.ArrayTypes[index] != current.ArrayTypes[index];
                    if (old.Elements[index] == current.Elements[index] && !typeChanged)
                        continue;
                    var beforeValue = BacnetDisplay.PriorityCellValue(old.Elements[index]);
                    var afterValue = BacnetDisplay.PriorityCellValue(current.Elements[index]);
                    var oldType = typeChanged ? $" ({old.ArrayTypes[index]})" : "";
                    var currentType = typeChanged ? $" ({current.ArrayTypes[index]})" : "";
                    differences.Add(new Difference(row.Object, $"priority-array[{index + 1}]",
                        beforeValue, afterValue, typeChanged && beforeValue == afterValue ? "Type changed" : "Changed")
                    {
                        BeforeType = typesKnown ? old.ArrayTypes[index] : "",
                        AfterType = typesKnown ? current.ArrayTypes[index] : "",
                        RawBefore = old.Elements[index] + oldType,
                        RawAfter = current.Elements[index] + currentType
                    });
                    changed = true;
                }
                if (changed)
                    continue;
                // Equal display text may still encode a different datatype. Keep the raw change visible.
            }
            var notCaptured = old == null && (limitedBefore.Contains(row.Object) ||
                (!IsFull(baseline) && oldObjects.Contains(row.Object) && row.Property is "priority-array" or "relinquish-default"));
            var unverified = current == null && limitedAfter.Contains(row.Object);
            var change = notCaptured || unverified ? "Not captured" : old == null ? "Added" : current == null ? "Removed"
                : old.Error.Length > 0 || current.Error.Length > 0 ? "Read error"
                : old.Type != current.Type ? "Type changed" : "Changed";
            var left = notCaptured ? "Not captured in this baseline" : Describe(old, baselineContext[row.Object]);
            var right = unverified ? "Not enumerated in comparison" : Describe(current, liveContext[row.Object]);
            if (old != null && current != null && left == right)
            {
                // Constructed values can have identical summaries but different encoded content.
                if (old.Type != current.Type)
                {
                    left += $" ({old.Type})";
                    right += $" ({current.Type})";
                }
                else if (old.Raw != current.Raw)
                    change = "Encoding changed";
            }
            differences.Add(new Difference(row.Object, row.Selector, left, right, change)
            {
                RawBefore = notCaptured ? left : RawDescription(old),
                RawAfter = unverified ? right : RawDescription(current),
                BeforeHex = old?.Raw ?? "",
                AfterHex = current?.Raw ?? "",
                BeforeType = old?.Type ?? "",
                AfterType = current?.Type ?? ""
            });
        }
        return differences;
    }

    public static IEnumerable<object?[]> ExportRows(IEnumerable<Difference> differences, string device, string mode)
    {
        yield return new object?[] { "Object", "Property", "Baseline", "Live", "Change", "Readable baseline", "Readable live",
            "Object description", "Property name", "Baseline type", "Live type", "Baseline hex", "Live hex", "Device binding", "Mode" };
        foreach (var row in differences)
            yield return new object?[] { row.Object, row.Property, row.RawBefore, row.RawAfter, row.Change, row.Before, row.After,
                BacnetDisplay.ObjectReference(row.Object), WorkbenchExport.Selector(row.Property), row.BeforeType, row.AfterType,
                row.BeforeHex, row.AfterHex, device, mode };
    }

    private static string RawDescription(PropertyRow? row) => row == null ? "" :
        row.Property == "priority-array" && row.Error.Length == 0 && row.Elements.Length == 16
            ? string.Join("; ", row.Elements.Select((value, index) => $"P{index + 1}={value}")) : row.Result;

    private static string Describe(PropertyRow? row, IEnumerable<PropertyRow> context) => row == null ? "" :
        row.Error.Length > 0 ? row.DisplayError : BacnetDisplay.Value(row, context);
}
