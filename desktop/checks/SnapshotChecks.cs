using System.IO;
using System.Reflection;
using System.Text.Json;
using BACnetExplorer;
#if WINDOWS
using System.Windows.Controls;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
#else
using Avalonia.Controls;
using HorizontalAlignment = Avalonia.Layout.HorizontalAlignment;
#endif

internal static class SnapshotChecks
{
    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static EngineClient Start()
    {
        var previous = Environment.GetEnvironmentVariable("WORKBENCH_SNAPSHOT_FIXTURE");
        EngineClient engine;
        try
        {
            Environment.SetEnvironmentVariable("WORKBENCH_SNAPSHOT_FIXTURE", "1");
            var executable = Assembly.GetEntryAssembly()!.GetName().Name + (OperatingSystem.IsWindows() ? ".exe" : "");
            engine = new EngineClient(Path.Combine(AppContext.BaseDirectory, executable));
        }
        finally { Environment.SetEnvironmentVariable("WORKBENCH_SNAPSHOT_FIXTURE", previous); }
        return engine;
    }

    internal static async Task CheckControls(MainWindow window)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        void Set(string key, object? value) => typeof(MainWindow).GetField(key, flags)!.SetValue(window, value);
        T Field<T>(string key) => (T)typeof(MainWindow).GetField(key, flags)!.GetValue(window)!;
        object? Call(string name, params object?[] args) => typeof(MainWindow).GetMethod(name, flags)!.Invoke(window, args);
#if WINDOWS
        T Control<T>(string name) where T : System.Windows.FrameworkElement => (T)window.FindName(name);
#else
        T Control<T>(string name) where T : Control => window.FindControl<T>(name)!;
#endif
        async Task Wait()
        {
            if (Field<bool>("busy"))
                await Field<TaskCompletionSource>("operationDone").Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        await using var engine = Start();
        Set("engine", engine);
        Set("connected", true);
        var peer = new Peer { Key = "fixture", Device = "8:1" };
        Set("selectedPeer", peer);
        var back = Control<Button>("BackButton");
        var discover = Control<Button>("DiscoverButton");
#if WINDOWS
        var root = (System.Windows.FrameworkElement)window.Content;
        void Layout()
        {
            var size = new System.Windows.Size(1530, 850);
            root.Measure(size);
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();
        }
        double Width(Button b) => b.ActualWidth;
#else
        void Layout() => window.UpdateLayout();
        double Width(Button b) => b.Bounds.Width;
#endif
        Layout();
        var sidebar = Width(discover);
        Set("focusedPeer", peer);
        Call("SetNavigationView");
        Layout();
        Require(sidebar > 200 && Math.Abs(Width(back) - sidebar) < 1 &&
            back.HorizontalContentAlignment == HorizontalAlignment.Center && discover.HorizontalContentAlignment == HorizontalAlignment.Center,
            "All devices and Discover must span the same sidebar with centered labels.");
        Console.WriteLine($"PASS: All devices and Discover centered at {sidebar:F1} DIPs.");
        Set("focusedPeer", null);
        Call("SetNavigationView");
        var objects = Field<System.Collections.ObjectModel.ObservableCollection<ObjectRow>>("objects");
        objects.Add(new ObjectRow { Owner = peer, Object = "10:7", Name = "Setpoints" });
        objects.Add(new ObjectRow { Owner = peer, Object = "0:1" });
        Call("UpdateNavigationSummary");
        var picker = Control<ComboBox>("FileObject");
        Require(picker.Items.Count == 1 && picker.SelectedItem == null, "File picker did not require an explicit choice.");
        picker.SelectedIndex = 0;
        await Wait();
        Require(Control<TextBlock>("FileDetails").Text!.Contains("24 bytes") && !Control<Button>("FileUploadButton").IsEnabled
            && Control<Button>("FileDownloadButton").IsEnabled, "File selection did not read metadata or respect read-only status.");
        Call("CheckContents", null, null);
        await Wait();
        Require(Control<TextBlock>("FileSample").Text!.Contains("text"), "File preview did not sample the selected object.");
        Require(Field<string>("reportedFileType") == "text/csv", "File type hint was lost.");
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Task Download(Func<string, string, Task<string>> save) => (Task)Call("DownloadTo", save)!;
        try
        {
            await Download((name, filter) =>
            {
                Require(name == "bacnet-file.csv" && filter.Contains("*.csv"), "Metadata did not guide the stream name.");
                return Task.FromResult(path);
            });
            Require(File.ReadAllBytes(path).AsSpan().SequenceEqual("Setpoint,22"u8), "Stream bytes changed.");
            Control<TextBox>("FileOffset").Text = "9";
            await Download((name, _) =>
            {
                Require(name == "bacnet-file.bin", "Partial stream misidentified.");
                return Task.FromResult(path);
            });
            Require(File.ReadAllBytes(path).AsSpan().SequenceEqual("22"u8), "Partial file offset lost.");
            Control<TextBox>("FileOffset").Text = "0";
            try
            {
                await Download((_, _) => throw new OperationCanceledException());
                throw new InvalidOperationException("Save cancellation was ignored.");
            }
            catch (OperationCanceledException) { }
            Require(File.ReadAllBytes(path).AsSpan().SequenceEqual("22"u8), "Canceled Save modified the file.");
            Control<CheckBox>("RecordMode").IsChecked = true;
            await Download((name, _) =>
            {
                Require(name == "bacnet-records.json", "Record mode must preserve its format.");
                return Task.FromResult(path);
            });
            Require(JsonSerializer.Deserialize<string[]>(File.ReadAllText(path))!.SequenceEqual(new[] { "AQI=", "Aw==" }),
                "Record boundaries changed.");
            Control<CheckBox>("RecordMode").IsChecked = false;
        }
        finally { if (File.Exists(path)) File.Delete(path); }
        Console.WriteLine("PASS: multi-block file download, partial bytes, canceled Save and Base64 records.");
        Control<ComboBox>("CaptureMode").SelectedIndex = 1;
        Call("CaptureBaseline", null, null);
        await Wait();
        var captured = Field<List<PropertyRow>>("baseline");
        Require(Snapshot.IsFull(captured), "Full capture selection ignored.");
        var summary = Control<TextBlock>("SnapshotSummary");
        Call("CompareSnapshot", captured, "File");
        Require(summary.Text!.StartsWith("0 differences · "), "Zero changes must use the plural.");
        var omitted = captured.First(row => row.Property == "object-name");
        Call("CompareSnapshot", captured.Where(row => row != omitted).ToList(), "File");
        Require(summary.Text!.StartsWith("1 difference · "), "One change must use the singular.");
        await engine.Call("fixture-mode", new
        {
            mode = "changed"
        });
        Control<ComboBox>("CaptureMode").SelectedIndex = 0;
        Call("CompareLive", null, null);
        await Wait();
        Require(Field<List<Difference>>("differences").Count == 6 && Control<Button>("ExportDiffButton").IsEnabled,
            "Live comparison did not reuse the full baseline mode.");
        Require(summary.Text!.StartsWith("6 differences · "), "Multiple changes must use the plural.");
        Console.WriteLine("PASS: snapshot summaries for zero, one and multiple differences.");
        Call("SetBaseline", new List<PropertyRow>());
        Require(!Control<Button>("ExportDiffButton").IsEnabled, "A stale comparison can still be exported.");
        objects.Clear();
        Set("selectedPeer", null);
        Set("connected", false);
        Set("dirty", false);
        Call("UpdateNavigationSummary");
        Require(picker.SelectedItem == null && !Control<Button>("FileDownloadButton").IsEnabled, "Stale file selection after disconnect.");
        Console.WriteLine("PASS: file selection, details, sample, full capture, compare and disconnect through desktop controls.");
    }

    internal static async Task Run()
    {
        await using var engine = Start();
        async Task<List<PropertyRow>> Capture() => await Snapshot.Capture(engine, "fixture",
            await engine.Call("inventory"), () => false);

        var baseline = await Capture();
        Require(baseline.Count == 9 && baseline.Count(row => row.Error.Length > 0) == 3,
            "Snapshot lost observations or optional-property errors.");
        Require(baseline.Single(row => row.Object == "2:1" && row.Property == "priority-array").Elements.Length == 16,
            "Snapshot lost priority slot boundaries.");
        baseline = JsonSerializer.Deserialize<List<PropertyRow>>(WorkbenchExport.SaveDocument(baseline, baseline), EngineClient.Json)!;

        await engine.Call("fixture-mode", new
        {
            mode = "override"
        });
        var live = await Capture();
        var changes = Snapshot.Compare(baseline, live);
        Require(changes.Count == 2 && changes.Single(row => row.Property == "priority-array[8]").After == "12.5"
            && changes.Single(row => row.Property == "priority-array[16]").After == "3",
            "New priority 8/16 overrides were not isolated by slot.");
        CheckSavedPriorities(live);
        var releases = Snapshot.Compare(live, baseline);
        Require(releases.Count == 2 && releases.All(row => row.After == "null" && row.RawAfter == "null"),
            "Comparison did not show released priorities as null.");
        var exported = WorkbenchExport.Diagnostic(JsonSerializer.SerializeToElement(releases, WorkbenchExport.CamelCase))!;
        Require(exported[0]!["before"]!.GetValue<string>() == "12.5" &&
            exported[0]!["after"]!.GetValue<string>() == "null" && !exported[0]!.AsObject().ContainsKey("displayValue"),
            "Mac export did not preserve the plain comparison values.");
        await engine.Call("fixture-mode", new
        {
            mode = "typed"
        });
        var typeChange = Snapshot.Compare(live, await Capture()).Single();
        Require(typeChange.Property == "priority-array[16]" && typeChange.Before == "3" && typeChange.After == "3" &&
            typeChange.Change == "Type changed" && typeChange.RawBefore == "3 (unsigned)" && typeChange.RawAfter == "3 (real)",
            "A datatype-only change was lost or added type labels to plain values.");
        var legacy = baseline.Where(row => row.Property is not ("priority-array" or "relinquish-default")).ToList();
        Require(Snapshot.Compare(legacy, live).All(row => row.Change == "Not captured"),
            "An older baseline invented historical priority values.");

        await engine.Call("fixture-mode", new
        {
            mode = "default"
        });
        Require(Snapshot.Compare(live, await Capture()).Single().Property == "relinquish-default",
            "Relinquish default change was lost.");
        await engine.Call("fixture-mode", new
        {
            mode = "denied"
        });
        Require(Snapshot.Compare(baseline, await Capture()).Any(row => row.Property == "priority-array" && row.Change == "Read error"),
            "A failed priority read appeared as released slots.");
        await engine.Call("fixture-mode", new
        {
            mode = "malformed"
        });
        Require((await Capture()).Any(row => row.Object == "2:1" && row.Property == "priority-array" && row.Error.Contains("sixteen")),
            "Malformed priority data was accepted as a complete array.");

        await engine.Call("fixture-mode", new
        {
            mode = "missing"
        });
        try
        {
            _ = await Capture();
            throw new Exception("Missing priority result was silently accepted.");
        }
        catch (InvalidDataException) { }
        var cancellationChecks = 0;
        await engine.Call("fixture-mode", new
        {
            mode = "normal"
        });
        try
        {
            baseline = await Snapshot.Capture(engine, "fixture", await engine.Call("inventory"), () => ++cancellationChecks > 1);
            throw new Exception("Canceled snapshot replaced the baseline.");
        }
        catch (OperationCanceledException) { }
        Require(baseline.Count == 9, "Cancellation changed the previous baseline.");
        var other = live.Select(row => new PropertyRow { Device = "different-address", Object = row.Object, Property = row.Property }).ToList();
        try
        {
            Snapshot.Compare(baseline, other);
            throw new Exception("Cross-device baseline was accepted.");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("different device binding")) { }
        await engine.Call("fixture-mode", new
        {
            mode = "large"
        });
        var readsBefore = (await engine.Call("fixture-counts")).GetInt32();
        Require((await Capture()).Count == 390 && (await engine.Call("fixture-counts")).GetInt32() - readsBefore == 2,
            "A snapshot spanning batches lost observations or exceeded its read-batch bound.");
        await CheckFull(engine, baseline);
        CheckFiles();
        Console.WriteLine("PASS: Windows and Mac save exact priority slots and report plain values, releases and datatype changes.");
    }

    private static async Task CheckFull(EngineClient engine, List<PropertyRow> quick)
    {
        var progress = new List<int>();
        async Task<List<PropertyRow>> Full(string mode)
        {
            await engine.Call("fixture-mode", new
            {
                mode
            });
            return await Snapshot.CaptureFull(engine, "fixture", () => false, (index, count) =>
            {
                Require(count == 3, "Unexpected inventory size.");
                progress.Add(index);
            });
        }
        var original = await Full("normal");
        Require(progress.SequenceEqual(new[] { 1, 2, 3 }) && Snapshot.IsFull(original) && !Snapshot.IsFull(quick),
            "Full capture did not read the complete inventory.");
        var workspace = new Workspace { Baseline = original };
        var saved = WorkbenchExport.SaveDocument(workspace, original, camelCase: true);
        var baseline = JsonSerializer.Deserialize<Workspace>(saved, EngineClient.Json)!.Baseline;
        var copy = JsonSerializer.Deserialize<List<PropertyRow>>(WorkbenchExport.SaveDocument(original, original), EngineClient.Json)!;
        Require(Snapshot.IsFull(copy) && Snapshot.Compare(baseline, copy).Count == 0, "Full snapshot round trip failed.");
        var comparison = await Full("changed");
        var diff = Snapshot.Compare(baseline, comparison);
        Require(diff.Count == 6 && diff.Any(r => r.Property == "512[2]" && r.Change == "Changed")
            && diff.Any(r => r.Property == "weekly-schedule" && r.Change == "Encoding changed")
            && diff.Any(r => r.Property == "priority-array[8]" && r.Before == "null" && r.After == "12")
            && diff.Any(r => r.Property == "reliability" && r.Change == "Read error")
            && diff.Any(r => r.Property == "description" && r.Change == "Removed")
            && diff.Any(r => r.Property == "relinquish-default" && r.Change == "Added"),
            "Full comparison lost a property, error, priority, indexed vendor or encoded value change.");
        var csv = Snapshot.ExportRows(diff, "fixture", Snapshot.Mode(baseline)).ToArray();
        Require(csv.Length == diff.Count + 1 && csv.All(r => r.Length == csv[0].Length)
            && csv.Any(r => Equals(r[1], "weekly-schedule") && Equals(r[11], "01") && Equals(r[12], "02")
                && Equals(r[13], "fixture") && Equals(r[14], "Full device")), "Full CSV evidence lost.");
        var partial = await Full("limited");
        Require(Snapshot.Compare(baseline, partial).Single(r => r.Property == "description").Change == "Not captured"
            && Snapshot.Compare(partial, baseline).Single(r => r.Property == "description").Change == "Not captured",
            "A limited read was reported as an addition or deletion.");
        try
        {
            Snapshot.Compare(quick, original);
            throw new Exception("Cross-mode comparison was accepted.");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("Quick")) { }
        try
        {
            await Full("mismatch");
            throw new Exception("Another object's response was accepted.");
        }
        catch (InvalidDataException) { }
        await engine.Call("fixture-mode", new
        {
            mode = "normal"
        });
        var stop = false;
        try
        {
            baseline = await Snapshot.CaptureFull(engine, "fixture", () => stop, (_, _) => stop = true);
            throw new Exception("Cancel did not stop capture.");
        }
        catch (OperationCanceledException) { }
        Require(Snapshot.Compare(original, baseline).Count == 0, "Canceled capture replaced baseline.");
        Console.WriteLine("PASS: Full device snapshots, partial reads, workspace and file round trips, property and CSV differences.");
    }

    private static void CheckFiles()
    {
        var device = new Peer { Key = "one" };
        var second = new Peer { Key = "two" };
        var files = FileChoice.List(device, [
            new ObjectRow { Object = "10:7", Name = "Settings", Owner = device },
            new ObjectRow { Object = "10:7", Name = "Other", Owner = second },
            new ObjectRow { Object = "0:1", Owner = device }
        ]);
        var file = files.Single();
        Require(file.ToString().Contains("Settings") && file.ToString().Contains("instance 7"), "File choice must include name and instance.");
        PropertyRow Row(string name, string value) => new()
        {
            Object = file.Id,
            Device = device.Key,
            Property = name,
            Value = value
        };
        var info = file.Details([Row("file-size", "0"), Row("file-access-method", "enumerated:1"), Row("file-type", "text/plain"), Row("read-only", "true")]);
        Require(info.Summary.Contains("0 bytes") && info.Summary.Contains("text/plain") && info.Records == false && info.ReadOnly,
            "File metadata did not distinguish an empty file from a failed read.");
        var failed = Row("file-size", "5");
        failed.Error = "Access denied";
        var unrelated = Row("file-size", "100");
        unrelated.Device = second.Key;
        var partial = file.Details([failed, unrelated, Row("file-access-method", "enumerated:0")]);
        Require(partial.Summary.Contains("Size unavailable") && partial.Records == true, "Wrong target, size or record mode.");
        Require(FileDownload.Detect([0x41, 0xc3], false).Description.Contains("text")
            && FileDownload.Detect([], true).Description == "Empty file", "File sample classification failed.");
        void CheckName(string extension, ReadOnlySpan<byte> data, string type = "", int start = 0)
        {
            var format = FileDownload.ForStream(data, start, type);
            Require(format.Name == $"bacnet-file.{extension}" && format.Filter.Contains($"|*.{extension}|"),
                $"Expected .{extension}, got {format.Name} for {type} at {start}.");
        }
        CheckName("csv", "Temp,Value\r\n\"Room, 1\",22\r\n"u8);
        CheckName("csv", "A,B\nC,D"u8);
        CheckName("csv", "one;two"u8, "Text/CSV; charset=utf-8");
        CheckName("txt", "Room, 22"u8);
        CheckName("txt", "One,two\nThree,four,five"u8);
        CheckName("txt", "Setpoint 22°C"u8, "application/octet-stream");
        CheckName("txt", [0xff, 0xfe, 65, 0]);
        CheckName("txt", [0xfe, 0xff, 0, 65]);
        CheckName("bin", "Setpoint,22\0"u8, "text/csv");
        CheckName("bin", [0x41, 0xc3], "text/plain");
        CheckName("bin", [], "csv");
        CheckName("pdf", "%PDF-1.7\n% fixture"u8, "text/csv");
        CheckName("zip", [80, 75, 3, 4, 0, 0, 0, 0], "text/plain");
        CheckName("gz", [31, 139, 8, 0, 0, 0, 0, 0]);
        CheckName("png", [137, 80, 78, 71, 13, 10, 26, 10, 1, 2, 3]);
        CheckName("gif", "GIF89a"u8);
        CheckName("jpg", [255, 216, 255, 225, 0, 2]);
        CheckName("bin", [0, 127, 192, 8, 1], "text/csv");
        CheckName("bin", []);
        CheckName("txt", "North Δ · 21°C\r\n😀"u8, "text/plain");
        CheckName("txt", [255, 254, 65, 0, 66, 0]);
        CheckName("csv", "time,temperature\r\n11,21\r\n12,22\r\n"u8, "text/csv");
        CheckName("bin", "xxx%PDF-1.7\nfixture"u8[3..], "application/pdf", 3);
        CheckName("bin", [.. System.Text.Encoding.UTF8.GetBytes(new string('A', 1500)), 0, 255], "text/plain");
        CheckName("txt", System.Text.Encoding.UTF8.GetBytes(new string('a', 47) + "Δ" + new string('b', 300)), "text/plain");
        Console.WriteLine("PASS: Device-specific File picker, reported size/type, sample detection and download names.");
    }

    private static void CheckSavedPriorities(List<PropertyRow> rows)
    {
        var priorities = rows.Single(row => row.Object == "2:1" && row.Property == "priority-array");
        var error = rows.Single(row => row.Object == "2:2" && row.Property == "priority-array");
        var fallback = rows.Single(row => row.Object == "2:1" && row.Property == "relinquish-default");
        var expected = Enumerable.Repeat("null", 16).ToArray();
        expected[7] = "12.5";
        expected[15] = "3";
        var summary = string.Join("; ", expected.Select((value, index) => $"PV{index + 1}={value}"));
        var priorityIndex = rows.IndexOf(priorities);
        var errorIndex = rows.IndexOf(error);
        var defaultIndex = rows.IndexOf(fallback);
        using var baseline = JsonDocument.Parse(WorkbenchExport.SaveDocument(rows, rows));
        Require(baseline.RootElement[priorityIndex].GetProperty("DisplayValue").GetString() == summary &&
            baseline.RootElement[defaultIndex].GetProperty("DisplayValue").GetString() == "5" &&
            baseline.RootElement[errorIndex].GetProperty("DisplayError").GetString() == error.Error,
            "Baseline did not save every plain priority, the default and a distinct read error.");
        var workspace = new Workspace { Baseline = rows };
        foreach (var camelCase in new[] { false, true })
        {
            var saved = WorkbenchExport.SaveDocument(workspace, rows, camelCase);
            using var json = JsonDocument.Parse(saved);
            var savedRows = json.RootElement.GetProperty(camelCase ? "baseline" : "Baseline");
            Require(savedRows[priorityIndex].GetProperty(camelCase ? "displayValue" : "DisplayValue").GetString() == summary,
                "Workspace did not display all sixteen slots.");
            var loaded = JsonSerializer.Deserialize<Workspace>(saved, EngineClient.Json)!;
            Require(loaded.Baseline[priorityIndex].Elements.SequenceEqual(expected) &&
                Snapshot.Compare(rows, loaded.Baseline).Count == 0, "Workspace changed the saved priority baseline.");
        }
    }

    internal static void Serve()
    {
        var mode = "normal";
        var reads = 0;
        PropertyRow Row(string id, string property) => new()
        {
            Device = "fixture",
            Object = id,
            Property = property
        };
        while (Console.ReadLine() is { } line)
        {
            using var document = JsonDocument.Parse(line);
            var request = document.RootElement;
            var operation = request.GetProperty("op").GetString();
            var args = request.GetProperty("args");
            object result;
            if (operation == "fixture-mode")
            {
                mode = args.GetProperty("mode").GetString()!;
                result = true;
            }
            else if (operation == "fixture-counts")
                result = reads;
            else if (operation is "inventory" or "object-list")
            {
                var ids = mode == "large" ? Enumerable.Range(1, 130).Select(index => $"2:{index}").ToArray()
                    : new[] { "2:1", "2:2", "8:1" };
                result = new
                {
                    objects = ids.Select(id => new { @object = id }),
                    enrichment = new
                    {
                        rows = ids.Select(id => Row(id, "object-name"))
                    }
                };
            }
            else if (operation == "properties")
            {
                var id = args.GetProperty("object").GetString()!;
                var changed = mode == "changed";
                var rows = new List<PropertyRow> { Row(id, "object-name") };
                if (mode == "mismatch")
                    rows[0].Device = "other";
                if (id == "2:1")
                {
                    var vendor = Row(id, "512");
                    vendor.Index = 2;
                    vendor.Value = changed ? "new" : "old";
                    rows.Add(vendor);
                    var priority = Row(id, "priority-array");
                    priority.Elements = Enumerable.Repeat("null", 16).ToArray();
                    if (changed)
                        priority.Elements[7] = "12";
                    rows.Add(priority);
                    if (mode != "limited")
                        rows.Add(Row(id, changed ? "relinquish-default" : "description"));
                }
                else if (id == "2:2")
                {
                    var schedule = Row(id, "weekly-schedule");
                    schedule.Value = "constructed";
                    schedule.Raw = changed ? "02" : "01";
                    rows.Add(schedule);
                }
                else
                {
                    var status = Row(id, "reliability");
                    if (changed)
                        status.Error = "Access denied";
                    rows.Add(status);
                }
                result = mode == "limited" ? new
                {
                    rows,
                    fallbackReason = "ALL rejected"
                } : new
                {
                    rows
                };
            }
            else if (operation == "read" && args.GetProperty("selections")[0].GetProperty("object").GetString() == "10:7")
            {
                var size = Row("10:7", "file-size");
                size.Value = "24";
                var access = Row("10:7", "read-only");
                access.Value = "true";
                var type = Row("10:7", "file-type");
                type.Value = "text/csv";
                result = new
                {
                    rows = new[] { size, access, type }
                };
            }
            else if (operation == "file-read" && args.GetProperty("object").GetString() == "10:7"
                && args.GetProperty("fileCount").GetInt32() <= 1024)
            {
                var offset = args.GetProperty("offset").GetInt32();
                if (args.GetProperty("recordMode").GetBoolean())
                    result = new
                    {
                        offset,
                        records = new[] { offset == 0 ? "AQI=" : "Aw==" },
                        eof = offset == 1
                    };
                else
                    result = new
                    {
                        offset,
                        data = Convert.ToBase64String(offset == 0 ? "Setpoint,"u8 : "22"u8),
                        eof = offset == 9
                    };
            }
            else if (operation == "read")
            {
                reads++;
                if (args.GetProperty("selections").GetArrayLength() > 256)
                    throw new InvalidOperationException("Snapshot read exceeded its batch size.");
                var rows = new List<PropertyRow>();
                foreach (var selection in args.GetProperty("selections").EnumerateArray())
                {
                    var row = Row(selection.GetProperty("object").GetString()!, selection.GetProperty("property").GetString()!);
                    if (row.Object == "8:1" || row.Object == "2:2" && row.Property == "priority-array")
                        row.Error = "Unsupported property";
                    else if (row.Property == "priority-array")
                    {
                        row.Elements = Enumerable.Repeat("null", mode == "malformed" ? 15 : 16).ToArray();
                        if (mode is "override" or "default" or "typed")
                        {
                            row.Elements[7] = "12.5";
                            row.Elements[15] = "3";
                            row.ArrayTypes = Enumerable.Repeat("null", 16).ToArray();
                            row.ArrayTypes[7] = "real";
                            row.ArrayTypes[15] = mode == "typed" ? "real" : "unsigned";
                        }
                        row.Raw = mode switch
                        {
                            "typed" => "02",
                            "override" or "default" => "01",
                            _ => "00"
                        };
                        if (mode == "denied")
                        {
                            row.Error = "Read access denied";
                            row.Elements = [];
                            row.Raw = "";
                        }
                    }
                    else
                    {
                        row.Value = mode == "default" && row.Object == "2:1" ? "6" : "5";
                        row.Raw = row.Value;
                    }
                    rows.Add(row);
                }
                if (mode == "missing")
                    rows.RemoveAt(0);
                result = new
                {
                    rows
                };
            }
            else
                throw new InvalidOperationException("Snapshot attempted an unexpected or mutating operation: " + operation);
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                id = request.GetProperty("id").GetInt64(),
                result
            }, EngineClient.Json));
        }
    }
}
