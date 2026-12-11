using BACnetExplorer;

internal static class TestWindow
{
    internal static MainWindow Open()
    {
        var window = new MainWindow(false) { WindowState = WindowState.Normal, Width = 1530, Height = 850 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }
}
