using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using BACnetExplorer;

internal static class PageChecks
{
    private static readonly string[] Headers = ["Explorer", "Watch & trends", "Snapshots", "Events", "Object management", "Files & device", "Diagnostics", "Activity"];
    private static readonly string[] Actions = ["Refresh objects", "Read now", "Compare live", "Read active events", "Create object…", "Download file…", "Connection counters", "Export activity"];
    private static readonly double[] WindowsTabOffsets = [0, 76.7, 195.5, 284, 350.1, 498.5, 606.6, 702.7];

    internal static void Run(string? directory = null, string? explorerImage = null)
    {
        var window = TestWindow.Open();
        if (Application.Current?.Name != "Go BACnet Workbench")
            throw new InvalidOperationException($"Unexpected Mac application name '{Application.Current?.Name}'.");
        if (NativeMenu.GetMenu(Application.Current!)?.Items.OfType<NativeMenuItem>().Count(item => item.Header == "About Go BACnet Workbench") != 1 ||
            window.FindControl<Button>("AboutButton")?.Content as string != "About")
            throw new InvalidOperationException("Missing Workbench About command.");
        var about = new AboutWindow();
        var version = typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
        if (about.Title != "About Go BACnet Workbench" || about.Content is not StackPanel content ||
            !content.Children.OfType<TextBlock>().Any(block => block.Text?.StartsWith($"Version {version} · ") == true))
            throw new InvalidOperationException("About must show the running Workbench version.");
        about.Close();
        var tabs = window.FindControl<TabControl>("Tabs")!;
        var pages = tabs.Items.Cast<TabItem>().ToArray();
        if (!pages.Select(page => page.Header as string).SequenceEqual(Headers))
            throw new InvalidOperationException("Mac workspace tabs differ from the Windows baseline.");

        if (directory != null)
            Directory.CreateDirectory(directory);
        for (var i = 0; i < pages.Length; i++)
        {
            tabs.SelectedIndex = i;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            if (window.ClientSize == new Size(1530, 850))
            {
                var offset = pages[i].Bounds.X - pages[0].Bounds.X;
                if (Math.Abs(offset - WindowsTabOffsets[i]) > 5 || pages[i].Bounds.Y != pages[0].Bounds.Y)
                    throw new InvalidOperationException($"{Headers[i]} tab starts at {offset} DIPs from Explorer, expected {WindowsTabOffsets[i]}.");
            }
            var action = tabs.GetVisualDescendants().OfType<Button>().SingleOrDefault(b => Equals(b.Content, Actions[i]) && b.IsEffectivelyVisible);
            if (action == null || action.Bounds.Width <= 0 || action.Bounds.Height <= 0)
                throw new InvalidOperationException($"Missing visible {Actions[i]} button on {Headers[i]}.");
            if (directory == null && (i != 0 || explorerImage == null))
                continue;
            using var bitmap = new RenderTargetBitmap(PixelSize.FromSize(window.ClientSize, 1), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(directory == null ? explorerImage! : Path.Combine(directory, $"{i + 1}-{Headers[i].Replace(" & ", "-").Replace(' ', '-')}.png"), PngBitmapEncoderOptions.Default);
            Console.WriteLine($"{Headers[i]}: tab {pages[i].Bounds}; workspace origin {tabs.TranslatePoint(new Point(), window)}, size {tabs.Bounds.Size}; client {window.ClientSize}");
        }
        if (directory == null)
        {
            window.Width = 1120;
            window.Height = 760;
            tabs.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            if (window.FindControl<DataGrid>("WatchGrid")!.Bounds.Height < 80 ||
                window.FindControl<Control>("Chart")!.Bounds.Height < 48)
                throw new InvalidOperationException("The compact Watch layout must leave room for both the table and chart.");
            tabs.SelectedIndex = 5;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var mode = window.FindControl<ComboBox>("CommunicationMode")!;
            foreach (var name in new[] { "CommunicationMinutes", "CommunicationPassword" })
            {
                var field = window.FindControl<TextBox>(name)!;
                if (field.Bounds.Height != mode.Bounds.Height ||
                    field.TranslatePoint(new Point(), window)?.Y != mode.TranslatePoint(new Point(), window)?.Y)
                    throw new InvalidOperationException($"Misaligned communication control: {name}.");
            }
        }
        window.Close();
        Console.WriteLine("PASS: all eight Windows workspace tabs expose their expected actions on Mac.");
    }
}
