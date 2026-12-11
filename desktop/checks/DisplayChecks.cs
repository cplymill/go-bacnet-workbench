
using System.Text.Json;
using BACnetExplorer;

internal static class DisplayChecks
{
    public static void Run()
    {
        static PropertyRow Row(string property, string type, string value, string id = "2:21") =>
            new()
            {
                Device = "device-binding",
                Object = id,
                Property = property,
                Type = type,
                Value = value,
                Raw = "910c"
            };

        var logs = Enumerable.Range(0, 1024).Where(type => ObjectLabels.MatchesCategory($"{type}:1", "log"));
        Check(logs.SequenceEqual([20, 25, 27]), "Logs must include only Trend Log, Event Log and Trend Log Multiple.");
        Check(ObjectLabels.MatchesCategory("46:1", "analog") && ObjectLabels.MatchesCategory("55:1", "binary")
            && ObjectLabels.MatchesCategory("1023:1", ""), "A type filter excluded a matching object.");

        var dateTime = Row("present-value", "raw", "", "44:1");
        dateTime.ArrayTypes = ["date", "time"];
        dateTime.ArrayValues = ["2026-12-13|7", "16:31:00.00"];
        Check(dateTime.DisplayValue.Contains("Sunday") && dateTime.ArrayValues[0] == "2026-12-13|7",
            "Date-time preview lost the weekday or changed the editable date.");

        var reliability = Row("reliability", "enumerated", "enumerated:12");
        Check(reliability.DisplayValue == "Communication Failure (12)", "Reliability code 12 is unnamed.");
        Check(Row("reliability", "enumerated", "enumerated:11").DisplayValue == "Unknown reliability code 11",
            "Reserved Reliability code was treated as an assigned choice.");
        Check(Row("status-flags", "bit-string", "bits:4:40").DisplayValue == "Fault (0100)", "Wrong order for status flags.");
        Check(Row("status-flags", "bit-string", "bits:4:00").DisplayValue == "No flags set (0000)", "Empty status flags are unclear.");
        Check(Row("object-type", "enumerated", "enumerated:2").DisplayValue == "Analog value (2)", "Object type is abbreviated.");
        Check(Row("units", "enumerated", "degrees-celsius").DisplayValue == "Degrees celsius", "Named units are unreadable.");
        var error = Row("present-value", "", "");
        error.Error = "BACnet error class 2, code 32";
        Check(error.DisplayError.Contains("Unknown property", StringComparison.Ordinal) && error.DisplayError.Contains("code 32", StringComparison.Ordinal),
            "Property error lost its name or protocol code.");

        var priority = Row("priority-array", "null", "", "5:1");
        priority.Elements = Enumerable.Repeat("null", 16).ToArray();
        priority.Elements[7] = "enumerated:1";
        priority.Elements[15] = "\"Heating\"";
        var binary = Row("present-value", "enumerated", "enumerated:1", "5:1");
        var active = Row("active-text", "character-string", "\"Fan running\"", "5:1");
        var indexed = Row("priority-array", "enumerated", "enumerated:1", "5:1");
        indexed.Index = 8;
        var defaultValue = Row("relinquish-default", "real", "0", "2:13");
        var units = Row("units", "enumerated", "degrees-celsius", "2:13");
        var context = new[] { priority, binary, active, indexed, defaultValue, units };
        PropertyEditPolicy.Apply(context);
        var priorityText = priority.DisplayValue.Split("; ");
        Check(binary.DisplayValue == "Fan running (1)" && priorityText.Length == 16 &&
            priorityText[0] == "PV1=null" && priorityText[7] == "PV8=1" && priorityText[15] == "PV16=Heating" &&
            indexed.DisplayValue == "1" && defaultValue.DisplayValue == "0",
            "Readable priority properties did not match the grid, or Present Value lost the device's binary label.");
        Check(PropertyValueEditor.EditText(binary) == "1" && PropertyValueEditor.EditText(reliability) == "12",
            "Display text leaked into a write editor.");
        Check(PropertyValueEditor.Choices(reliability, [reliability]).All(choice => choice.Value != "11"),
            "Reserved reliability code was offered for writing.");

        var multi = Row("present-value", "unsigned", "2", "19:7");
        var states = Row("state-text", "character-string", "", "19:7");
        states.ArrayValues = ["Off", "High"];
        var indexLength = Row("property-list", "unsigned", "2");
        indexLength.Index = 0;
        Check(indexLength.DisplayValue == "2", "Array size was interpreted as a property ID.");
        var workspace = new Workspace { Baseline = [reliability, error, multi, states] };
        var saved = WorkbenchExport.SaveDocument(workspace, workspace.Baseline);
        using var json = JsonDocument.Parse(saved);
        var rows = json.RootElement.GetProperty("Baseline");
        Check(rows[0].GetProperty("Value").GetString() == "enumerated:12" &&
            rows[0].GetProperty("DisplayValue").GetString() == "Communication Failure (12)"
            && rows[2].GetProperty("DisplayValue").GetString() == "High (2)", "Saved JSON lost raw fields or readable labels.");
        var loaded = JsonSerializer.Deserialize<Workspace>(saved, EngineClient.Json)!;
        Check(loaded.Version == 1 && loaded.Baseline[0].Raw == reliability.Raw && loaded.Baseline[0].Object == "2:21"
            && loaded.Baseline[2].Value == "2", "Labeled workspace cannot be loaded with existing selectors and raw observations.");
        var legacy = JsonSerializer.Serialize(workspace, EngineClient.Json);
        Check(JsonSerializer.Deserialize<Workspace>(legacy, EngineClient.Json)!.Baseline[0].DisplayValue == reliability.DisplayValue,
            "Legacy workspace requires a new display field.");
        using var wire = JsonDocument.Parse("""{"rpm":1,"rows":[{"device":"device","object":"2:21","property":"reliability","type":"enumerated","value":"enumerated:12","raw":"910c"}]}""");
        var result = WorkbenchExport.PropertyResult(wire.RootElement)!.AsObject();
        Check(result["rpm"]!.GetValue<int>() == 1 && result["rows"]![0]!["raw"]!.GetValue<string>() == "910c" &&
            result["rows"]![0]!["displayValue"]!.GetValue<string>() == "Communication Failure (12)", "Database export did not retain data with labels.");
        var propertyExport = WorkbenchExport.PropertyResult(JsonSerializer.SerializeToElement(new
        {
            rows = context
        },
            new JsonSerializerOptions(JsonSerializerDefaults.Web)))!["rows"]!;
        Check(propertyExport[0]!["displayValue"]!.GetValue<string>() == priority.DisplayValue &&
            propertyExport[0]!["elements"]![7]!.GetValue<string>() == "enumerated:1" &&
            propertyExport[3]!["displayValue"]!.GetValue<string>() == "1" &&
            propertyExport[4]!["displayValue"]!.GetValue<string>() == "0", "Property export altered the raw array or grid values.");
        var watch = new Watch();
        watch.Observe(reliability, "Poll");
        Check(watch.Value == reliability.DisplayValue && watch.Samples[0].Value == reliability.Value,
            "Watch labels replaced stored values.");
        using var traffic = JsonDocument.Parse("""[{"sourceNetwork":0,"sourceMAC":"ff","type":"1","bytes":4}]""");
        Check(WorkbenchExport.Diagnostic(traffic.RootElement)![0]!["displayType"]!.GetValue<string>() == "Unconfirmed request (1)", "APDU report lost its type name.");
        using var range = JsonDocument.Parse("""{"count":1,"firstSequence":1,"raw":"00","flags":{"FirstItem":true,"LastItem":false,"MoreItems":true}}""");
        Check(WorkbenchExport.Diagnostic(range.RootElement)!["displayFlags"]!.GetValue<string>() == "Includes first item · More items available", "ReadRange flags are unclear.");
        Check(new ActivityRow("", "", "", "remote BACnet Reject reason 9 (invoke 3)").DisplayResult.Contains("Unrecognized service (9)", StringComparison.Ordinal),
            "Activity did not name a rejection.");
        var decodedRule = new CalendarRule { Kind = "week", Month = "13", Week = "1", Weekday = "1" };
        Check(decodedRule.Summary == "Odd months · Days 1–7 (1) · Monday" && decodedRule.Weekday == "1",
            "Calendar readback lost the weekday label or changed the wire value.");
        Check(new CalendarRule { Kind = "date", Weekday = "7" }.Summary.EndsWith("Sunday", StringComparison.Ordinal),
            "Calendar weekday 7 must wrap to Sunday.");
        Check(new CalendarRule { Kind = "week", Month = "2", Week = "6", Weekday = "Mon" }.Summary == "February (2) · Last 7 days (6) · Monday", "Calendar rule uses numeric codes alone.");
        Check(new ScheduleEntry { Type = "enumerated", Value = "7" }.Label == "Choice 7", "Unknown schedule choice is unlabeled.");
        Console.WriteLine("PASS: BACnet labels resolve known values, flags and errors while preserving raw values in editors and saved/exported files.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
