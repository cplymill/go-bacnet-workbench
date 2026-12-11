using System.Runtime.InteropServices;
#if WINDOWS
using System.Windows;
using System.Windows.Controls;
#else
using Avalonia.Layout;
#endif

namespace BACnetExplorer;

internal sealed class AboutWindow : Window
{
    internal const string ProductName = "Go BACnet Workbench";
    internal const string Caption = "About " + ProductName;
    internal static string AppVersion => typeof(AboutWindow).Assembly.GetName().Version!.ToString(3);

    private static string Platform => OperatingSystem.IsMacOS()
        ? RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "macOS preview · Apple Silicon" : "macOS preview · Intel"
        : $"{(OperatingSystem.IsWindows() ? "Windows" : "Desktop")} · {RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()}";

    internal AboutWindow()
    {
        Title = Caption;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SizeToContent = SizeToContent.Height;
        Width = 420;
#if WINDOWS
        ResizeMode = ResizeMode.NoResize;
#else
        CanResize = false;
#endif
        var close = new Button
        {
            Content = "Close",
            IsCancel = true,
            IsDefault = true,
            MinWidth = 84,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        close.Click += (_, _) => Close();
        Content = new StackPanel
        {
            Margin = new Thickness(24),
            Children =
            {
                new TextBlock { Text = ProductName, FontSize = 22 },
                new TextBlock { Text = $"Version {AppVersion} · {Platform}", Margin = new Thickness(0, 6, 0, 20) },
                new TextBlock { Text = "© 2026 Clayton Plymill" },
                new TextBlock
                {
                    Text = "The Workbench application uses the Apache License 2.0. The compiled BACnet engine is licensed separately.",
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 6, 0, 16)
                },
                close
            }
        };
    }
}
