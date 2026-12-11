using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Media;

namespace BACnetExplorer.CrossPlatform;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args) => BuildApp().StartWithClassicDesktopLifetime(args);
    public static AppBuilder BuildApp() => AppBuilder.Configure<WorkbenchApp>().UsePlatformDetect().WithInterFont();
}

public sealed class WorkbenchApp : Application
{
    public WorkbenchApp()
    {
        // macOS builds the application menu before the main window opens.
        Name = AboutWindow.ProductName;
    }

    public override void Initialize()
    {
        var menu = new NativeMenu();
        var about = new NativeMenuItem(AboutWindow.Caption);
        about.Click += (_, _) =>
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: MainWindow owner })
                owner.OpenAbout();
        };
        menu.Items.Add(about);
        NativeMenu.SetMenu(this, menu);

        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new FluentTheme());
        Styles.Add(new StyleInclude(new Uri("avares://GoBACnetWorkbench/"))
        {
            Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml")
        });
        Styles.Add(new StyleInclude(new Uri("avares://GoBACnetWorkbench/"))
        {
            Source = new Uri("avares://GoBACnetWorkbench/WorkbenchStyles.axaml")
        });
    }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
