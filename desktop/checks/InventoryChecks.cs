using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Data;
using BACnetExplorer;

internal static class InventoryChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static object? Invoke(MainWindow window, string name, params object?[] args) =>
        typeof(MainWindow).GetMethod(name, Private)!.Invoke(window, args);
    private static void Set(MainWindow window, string name, object value) =>
        typeof(MainWindow).GetField(name, Private)!.SetValue(window, value);
    private static T Field<T>(MainWindow window, string name) =>
        (T)typeof(MainWindow).GetField(name, Private)!.GetValue(window)!;
    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static EngineClient Start()
    {
        var previous = Environment.GetEnvironmentVariable("BACNET_WORKBENCH_INVENTORY_FIXTURE");
        try
        {
            Environment.SetEnvironmentVariable("BACNET_WORKBENCH_INVENTORY_FIXTURE", "1");
            return new EngineClient(Path.Combine(AppContext.BaseDirectory, "DesktopChecks.exe"));
        }
        finally { Environment.SetEnvironmentVariable("BACNET_WORKBENCH_INVENTORY_FIXTURE", previous); }
    }

    internal static async Task Run()
    {
        CheckPriorityCells();
        await using var engine = Start();
        var window = new MainWindow();
        await SnapshotChecks.CheckControls(window);
        Set(window, "engine", engine);
        ((DataGrid)window.FindName("ObjectGrid")).CanUserAddRows = false;
        var peer = new Peer { Key = "peer", Address = "offline fixture", Device = "8:1" };
        var objects = Field<ObservableCollection<ObjectRow>>(window, "objects");
        var elapsed = Stopwatch.StartNew();
        await (Task)Invoke(window, "LoadInventory", peer, true)!;
        elapsed.Stop();
        Check(objects.Count == 10000 && objects[9999].Name == "Point 9999" && objects[9999].Value == "9999", "Large inventory lost object/property correlation.");
        Console.WriteLine($"MEASURE: 10,000 objects / 30,000 properties loaded in {elapsed.Elapsed.TotalMilliseconds:F0} ms (includes fixture IPC and WPF updates).");

        Check(objects[2].Value.Length == 0 && objects.Count(row => row.Value.Length > 0) == 9999,
            "An unsuccessful property read counted as an observed present value.");
        var retained = objects[0];
        var inventoryGrid = (DataGrid)window.FindName("ObjectGrid");
        Set(window, "busy", true);
        inventoryGrid.SelectedItem = retained;
        inventoryGrid.SelectedItems.Add(objects[1]);
        inventoryGrid.SelectedItems.Add(objects[9]);
        await (Task)Invoke(window, "RefreshManagedObjects", peer)!;
        Set(window, "busy", false);
        Check(inventoryGrid.SelectedItems.OfType<ObjectRow>().ToHashSet().SetEquals(objects.Take(2)),
            "Management refresh lost surviving selections or kept a deleted row selected.");
        Check(objects.Count == 3 && ReferenceEquals(objects[0], retained) && retained.Name == "Point 0" &&
            retained.Value == "0" && retained.Units == "degrees-celsius", "Management refresh lost retained observations.");
        Check(peer.Children.OfType<ObjectRow>().SequenceEqual(objects), "Management refresh left stale peer objects.");

        ObjectRow? firstPageRow = null;
        var resets = 0;
        void Changed(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Reset)
                resets++;
            if (e.NewItems?.Count > 0 && firstPageRow == null)
                firstPageRow = (ObjectRow)e.NewItems[0]!;
        }
        objects.CollectionChanged += Changed;
        await (Task)Invoke(window, "LoadInventory", peer, false)!;
        objects.CollectionChanged -= Changed;
        Check(objects.Count == 3 && ReferenceEquals(objects[0], firstPageRow) && resets == 1,
            $"Object_List completion rebuilt streamed rows (resets: {resets}).");
        var view = CollectionViewSource.GetDefaultView(objects);
        ((TextBox)window.FindName("ObjectFilter")).Text = "AHU";
        Invoke(window, "ApplyObjectFilter");
        Check(!view.OfType<ObjectRow>().Any(), "Search fixture unexpectedly matched an unnamed row.");
        peer.Children.Add(new ObjectRow { Object = peer.Device, Owner = peer });
        await (Task)Invoke(window, "ReadObjectNames", peer)!;
        Check(view.OfType<ObjectRow>().Single().Object == "2:0", "Names arriving after search did not update filtered results.");
        var objectId = (TextBox)window.FindName("ObjectId");
        foreach (var name in new[] { "ReadPresentValueButton", "AdvancedReadPresentValueButton" })
        {
            var button = (Button)window.FindName(name);
            objectId.Text = "DEV:1";
            Check(button.Visibility == System.Windows.Visibility.Collapsed, "The Device object offered an unsupported Present Value read.");
            objectId.Text = "AV:1";
            Check(button.Visibility == System.Windows.Visibility.Visible, "The point inspector lost its Present Value action.");
        }
        ((TextBox)window.FindName("ObjectFilter")).Text = "";
        Invoke(window, "ApplyObjectFilter");
        var original = objects[0];
        await (Task)Invoke(window, "LoadInventory", peer, true)!;
        Check(ReferenceEquals(original, objects[0]), "Enrichment replaced an existing object row.");
        Check(objects[0].Name == "Point 0", "Enrichment did not refresh the retained row.");
        Console.WriteLine("PASS: inventory keeps streamed/enriched row identity and search follows arriving names.");

        Set(window, "connected", true);
        Set(window, "selectedPeer", peer);
        objects[0].Name = "";
        objects[0].Value = "prior sample";
        ((TextBox)window.FindName("ObjectFilter")).Text = "prior sample";
        Invoke(window, "ApplyObjectFilter");
        Set(window, "busy", true);
        ((DataGrid)window.FindName("ObjectGrid")).SelectedItem = objects[0];
        Set(window, "busy", false);
        await (Task)Invoke(window, "Run", "Search fixture", (Func<Task>)(() => (Task)Invoke(window, "ReadObjectNames", peer)!))!;
        Check((await engine.Call("cancel-count")).GetInt32() == 0, "A filter removing a selected row canceled background enrichment.");
        Check(!view.OfType<ObjectRow>().Any(), "Changed present values did not update search results.");
        Console.WriteLine("PASS: automatic filtering does not issue navigation cancellation.");
        ((TextBox)window.FindName("ObjectFilter")).Text = "";
        Invoke(window, "ApplyObjectFilter");
        await CheckWatchSelection(window, objects);
        Set(window, "polling", true);
        Set(window, "nextPoll", DateTimeOffset.MinValue);
        ((TextBox)window.FindName("PollInterval")).Text = "1";
        var watch = new Watch { Device = "peer", Object = "2:0" };
        Field<ObservableCollection<Watch>>(window, "watches").Add(watch);
        await engine.Call("arm-slow-poll");
        var monitoring = (Task)Invoke(window, "Monitor")!;
        var ran = false;
        elapsed.Restart();
        await (Task)Invoke(window, "Run", "Foreground fixture", (Func<Task>)(() =>
        {
            Check(monitoring.IsCompleted, "Foreground operation overlapped background read.");
            ran = true;
            return Task.CompletedTask;
        }))!;
        Check(ran && elapsed.Elapsed < TimeSpan.FromSeconds(2), "Foreground action waited for the slow background polling deadline.");
        Console.WriteLine($"PASS: foreground action interrupted a read-only poll and drained it in {elapsed.Elapsed.TotalMilliseconds:F0} ms.");
        watch.Observe(new PropertyRow { At = DateTimeOffset.UtcNow, Value = "42" }, "Poll");
        Set(window, "nextPoll", DateTimeOffset.MinValue);
        await engine.Call("arm-missing-result");
        await (Task)Invoke(window, "Monitor")!;
        Check(watch.Quality == "Error" && watch.Samples[^1].Number == null && watch.Samples[^1].Error.Length > 0,
            "A missing poll result retained a misleading continuous numeric trend.");
        Console.WriteLine("PASS: missing polling results record an explicit quality error and chart gap.");
        Set(window, "nextPoll", DateTimeOffset.MinValue);
        await engine.Call("arm-engine-exit");
        await (Task)Invoke(window, "Monitor")!;
        Check(!Field<bool>(window, "connected") && watch.Quality == "Connection lost", "Engine failure during polling was not surfaced immediately.");
        Console.WriteLine("PASS: terminal engine loss during polling marks the connection offline in the same cycle.");
    }

    private static async Task CheckWatchSelection(MainWindow window, ObservableCollection<ObjectRow> objects)
    {
        var objectGrid = (DataGrid)window.FindName("ObjectGrid");
        var watchGrid = (DataGrid)window.FindName("WatchGrid");
        var hint = (TextBlock)window.FindName("WatchEmptyHint");
        var tabs = (TabControl)window.FindName("Tabs");
        var watchTab = (TabItem)window.FindName("WatchTab");
        var watches = Field<ObservableCollection<Watch>>(window, "watches");
        var status = (TextBlock)window.FindName("Status");
        Task AddSelected() => (Task)Invoke(window, "AddSelectedWatches")!;

        objectGrid.SelectedItems.Clear();
        await AddSelected();
        Check(watches.Count == 0 && status.Text.Contains("Select one or more points", StringComparison.Ordinal),
            "Watch selected did not explain that it needs a selected point.");
        tabs.SelectedItem = watchTab;
        await System.Windows.Threading.Dispatcher.Yield();
        Check(hint.Visibility == System.Windows.Visibility.Visible, "An empty watch list did not explain how to add a point.");
        tabs.SelectedIndex = 0;

        var readDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var read = (Task)Invoke(window, "Run", "Inspect object fixture", (Func<Task>)(() => readDone.Task))!;
        objectGrid.SelectedItems.Add(objects[0]);
        objectGrid.SelectedItems.Add(objects[1]);
        var add = AddSelected();
        Check(!add.IsCompleted && watches.Count == 0, "Watch selected did not wait for the point inspection.");
        readDone.SetResult();
        await Task.WhenAll(read, add).WaitAsync(TimeSpan.FromSeconds(5));
        await System.Windows.Threading.Dispatcher.Yield();
        Check(watches.Count == 2 && watches.All(watch => watch.Device == "peer" && watch.Property == "present-value") &&
            watches.Select(watch => watch.Object).SequenceEqual(new[] { "2:0", "2:1" }) &&
            ReferenceEquals(tabs.SelectedItem, watchTab) && ReferenceEquals(watchGrid.SelectedItem, watches[0]) &&
            hint.Visibility == System.Windows.Visibility.Collapsed, "Watch selected did not open the list with the selected points.");
        await AddSelected();
        Check(watches.Count == 2, "Selecting existing watches added duplicates.");
        watches.Clear();
        Console.WriteLine("PASS: empty watch list guidance and adding selected points during an inspection.");
    }

    private static void CheckPriorityCells()
    {
        var window = new MainWindow();
        var grid = (DataGrid)window.FindName("PriorityGrid");
        var slots = Enumerable.Repeat("null", 16).ToArray();
        slots[7] = "12.5";
        slots[8] = "enumerated:1";
        slots[9] = "\"Heating\"";
        var priorities = new PropertyRow { Device = "peer", Object = "2:1", Property = "priority-array", Elements = slots };
        var fallback = new PropertyRow { Device = "peer", Object = "2:1", Property = "relinquish-default", Type = "real", Value = "0" };
        var units = new PropertyRow { Device = "peer", Object = "2:1", Property = "units", Type = "enumerated", Value = "degrees-celsius" };

        Invoke(window, "ShowPropertyRows", (object)new[] { priorities, fallback, units });
        var cells = ((string[][])grid.ItemsSource).Single();
        var expectedSlots = slots.ToArray();
        expectedSlots[8] = "1";
        expectedSlots[9] = "Heating";
        Check(cells.Length == 17 && cells.Take(16).SequenceEqual(expectedSlots) && cells[16] == "0",
            "The priority grid added labels or units to an observed value.");

        Invoke(window, "ShowPropertyRows", (object)new[] { priorities });
        Check(((string[][])grid.ItemsSource).Single()[16] == "Not read", "Missing Relinquish Default appeared as a null reading.");

        fallback.Error = "BACnet error class 2, code 32";
        Invoke(window, "ShowPropertyRows", (object)new[] { priorities, fallback });
        Check(((string[][])grid.ItemsSource).Single()[16].Contains("Unknown property", StringComparison.Ordinal),
            "The priority grid hid a Relinquish Default read error.");
        Console.WriteLine("PASS: priority cells show observed values without added labels or units and distinguish unavailable reads.");
    }

    internal static void Serve()
    {
        var output = new object();
        void Reply(object value)
        {
            lock (output)
                Console.WriteLine(JsonSerializer.Serialize(value));
        }
        var large = true;
        var slow = false;
        var missing = false;
        var exit = false;
        var cancels = 0;
        CancellationTokenSource? readStop = null;
        Task? active = null;
        while (Console.ReadLine() is { } line)
        {
            using var request = JsonDocument.Parse(line);
            var root = request.RootElement;
            var id = root.GetProperty("id").GetInt64();
            var op = root.GetProperty("op").GetString();
            if (op == "cancel")
            {
                cancels++;
                readStop?.Cancel();
                Reply(new
                {
                    id,
                    result = true
                });
                continue;
            }
            if (op == "cancel-count")
            {
                Reply(new
                {
                    id,
                    result = cancels
                });
                continue;
            }
            if (op == "arm-engine-exit")
            {
                exit = true;
                Reply(new
                {
                    id,
                    result = true
                });
                continue;
            }
            if (op == "read" && exit)
                break;
            if (op == "arm-slow-poll")
            {
                slow = true;
                Reply(new
                {
                    id,
                    result = true
                });
                continue;
            }
            if (op == "arm-missing-result")
            {
                missing = true;
                Reply(new
                {
                    id,
                    result = true
                });
                continue;
            }
            if (op == "normalize")
            {
                var result = root.GetProperty("args").GetProperty("selections").EnumerateArray()
                    .Select(selector => new PropertyRow
                    {
                        Object = selector.GetProperty("object").GetString()!,
                        Property = selector.GetProperty("property").GetString()!
                    }).ToArray();
                Reply(new
                {
                    id,
                    result
                });
            }
            else if (op == "object-list")
            {
                var objects = Enumerable.Range(0, 3).Select(i => new { @object = $"2:{i}", kind = "analog-value" }).ToArray();
                Reply(new
                {
                    id,
                    progress = true,
                    result = new
                    {
                        objects,
                        completed = 3,
                        total = 3
                    }
                });
                Reply(new
                {
                    id,
                    result = new
                    {
                        objects,
                        indexedFallback = true
                    }
                });
            }
            else if (op == "inventory")
            {
                var count = large ? 10000 : 3;
                large = false;
                var objects = Enumerable.Range(0, count).Select(i => new { @object = $"2:{i}", kind = "analog-value" }).ToArray();
                var rows = Enumerable.Range(0, count).SelectMany(i => new[] {
                    new PropertyRow { Device = "peer", Object = $"2:{i}", Property = "object-name", Value = $"Point {i}" },
                    new PropertyRow { Device = "peer", Object = $"2:{i}", Property = "present-value", Value = i.ToString(), Error = i == 2 ? "Unknown property" : "" },
                    new PropertyRow { Device = "peer", Object = $"2:{i}", Property = "units", Value = "degrees-celsius" }
                }).ToArray();
                Reply(new
                {
                    id,
                    result = new
                    {
                        objects,
                        enrichment = new
                        {
                            rows,
                            rpm = 1,
                            rp = 0,
                            splits = 0
                        },
                        indexedFallback = false
                    }
                });
            }
            else if (op == "read" && slow)
            {
                slow = false;
                readStop?.Dispose();
                readStop = new CancellationTokenSource();
                var token = readStop.Token;
                active = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(10), token);
                        Reply(new
                        {
                            id,
                            result = new
                            {
                                rows = Array.Empty<PropertyRow>()
                            }
                        });
                    }
                    catch (OperationCanceledException) { Reply(new { id, error = "Read canceled" }); }
                });
            }
            else if (op == "read")
            {
                var selectors = root.GetProperty("args").GetProperty("selections").EnumerateArray();
                if (selectors.Any(item => item.GetProperty("object").GetString() == "8:1" &&
                    item.GetProperty("property").GetString() == "present-value"))
                    throw new InvalidOperationException("Inventory requested Present Value for the Device object.");
                var rows = missing ? Array.Empty<PropertyRow>() : new[] {
                    new PropertyRow { Device = "peer", Object = "2:0", Property = "object-name", Value = "AHU" },
                    new PropertyRow { Device = "peer", Object = "2:0", Property = "present-value", Value = "5" }
                };
                Reply(new
                {
                    id,
                    progress = true,
                    result = new
                    {
                        rows
                    }
                });
                Reply(new
                {
                    id,
                    result = new
                    {
                        rows
                    }
                });
            }
            else
                throw new InvalidOperationException("Unexpected inventory fixture operation.");
        }
        readStop?.Cancel();
        active?.GetAwaiter().GetResult();
        readStop?.Dispose();
    }
}
