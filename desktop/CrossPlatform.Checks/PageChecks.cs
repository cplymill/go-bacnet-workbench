using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using BACnetExplorer;

internal static class PageChecks
{
    private static readonly string[] Headers = ["Explorer", "Watch & trends", "Snapshots", "Events", "Object management", "Files & device", "Diagnostics", "Activity"];
    private static readonly string[] Actions = ["Refresh objects", "Read now", "Compare live", "Read active events", "Create object…", "Download file…", "Connection counters", "Export activity"];

    internal static void Run(string? directory = null, string? explorerImage = null)
    {
        var window = TestWindow.Open();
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
        window.Close();
        Console.WriteLine("PASS: all eight Windows workspace tabs expose their expected actions on Mac.");
    }
}
