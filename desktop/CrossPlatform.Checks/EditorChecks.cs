using System.Text.Json;
using Avalonia.VisualTree;
using BACnetExplorer;

internal static class EditorChecks
{
    private static void Click(Control parent, string label)
    {
        var button = parent.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, label) && b.IsEffectivelyVisible);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static async Task Until(Func<bool> ready, string step)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!ready())
        {
            if (DateTime.UtcNow >= deadline)
                throw new TimeoutException(step);
            await Task.Delay(10);
        }
    }

    internal static async Task Run(EngineClient engine)
    {
        var peer = new Peer { Key = "fixture", Device = "8:1", Address = "offline fixture" };
        var schedule = new ScheduleEditorControl(engine, peer, "17:1", "Occupancy");
        var window = new Window { Content = schedule, Width = 1200, Height = 800 };
        window.Show();
        var week = schedule.FindControl<ScheduleWeekView>("WeekView")!;
        await Until(() => week.Document != null && !schedule.IsBusy, "Loading weekly schedule");
        schedule.FindControl<TextBox>("BlockStart")!.Text = "08:00";
        schedule.FindControl<TextBox>("BlockEnd")!.Text = "17:00";
        schedule.FindControl<TextBox>("BlockValue")!.Text = "true";
        Click(schedule, "Apply block");
        Click(schedule, "Copy to weekdays");
        if (week.Document!.Days.Take(5).Any(day => day.Count < 2) || week.Document.Days[5].Count != 0)
            throw new InvalidOperationException("Weekday copy changed the wrong schedule days.");
        var initial = week.Document;
        Click(schedule, "Save changes…");
        await Until(() => window.OwnedWindows.Any(), "Opening weekly confirmation");
        Click(window.OwnedWindows.Single(), "Cancel");
        var canceled = await engine.Call("editor-results");
        if (canceled.GetProperty("editorWrites").GetArrayLength() != 0)
            throw new InvalidOperationException("Canceled schedule write reached the engine.");
        Click(schedule, "Save changes…");
        await Until(() => window.OwnedWindows.Any(), "Confirming weekly save");
        Click(window.OwnedWindows.Single(), "Continue");
        await Until(() => !ReferenceEquals(initial, week.Document) && !schedule.IsBusy, "Weekly schedule readback");
        var calendar = new CalendarEditorControl(engine, peer, "6:1", "Holidays");
        window.Content = calendar;
        var grid = calendar.FindControl<DataGrid>("RuleGrid")!;
        await Until(() => grid.ItemsSource != null && !calendar.IsBusy, "Loading calendar");
        calendar.UpdateLayout();
        foreach (var label in new[] { "Add selected dates", "Add selected range", "Add recurring rule" })
        {
            var button = calendar.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, label));
            if (button.Bounds.Width != 290 || button.HorizontalContentAlignment != Avalonia.Layout.HorizontalAlignment.Center)
                throw new InvalidOperationException($"Calendar button must fill its column and center its label: {label}.");
        }
        Click(calendar, "Add recurring rule");
        if (grid.SelectedItem is not CalendarRule { Kind: "week" })
            throw new InvalidOperationException("Missing new calendar rule.");
        var initialRules = grid.ItemsSource;
        Click(calendar, "Save changes…");
        await Until(() => window.OwnedWindows.Any(), "Confirming calendar save");
        Click(window.OwnedWindows.Single(), "Continue");
        await Until(() => !ReferenceEquals(initialRules, grid.ItemsSource) && !calendar.IsBusy, "Calendar readback");
        var results = await engine.Call("editor-results");
        var writes = results.GetProperty("editorWrites");
        using var days = JsonDocument.Parse(writes[0].GetProperty("value").GetString()!);
        if (writes.GetArrayLength() != 2 || writes[0].GetProperty("expectedRaw").GetString() != "aa" ||
            writes[0].GetProperty("object").GetString() != "17:1" || days.RootElement[0][0].GetProperty("time").GetString() != ScheduleEntry.Clock(480) ||
            writes[1].GetProperty("expectedListRaw").GetString() != "cc" || writes[1].GetProperty("object").GetString() != "6:1" ||
            writes[1].GetProperty("rules").GetArrayLength() != 2 || results.GetProperty("calendarReads").GetInt32() != 2 ||
            results.GetProperty("scheduleReads").GetInt32() != 2)
            throw new InvalidOperationException("Structured editor write or readback differed from its preview.");
        window.Close();
        Console.WriteLine("PASS: weekly blocks, weekday copy, cancellation, recurring calendar rules, confirmed writes and readbacks through the Mac editors.");
    }
}
