using System.Runtime.InteropServices;

namespace BACnetExplorer;

public partial class OperationAlert : Window
{
    public OperationAlert()
    {
        InitializeComponent();
    }

    private readonly bool localNetworkSendFailed;

    internal OperationAlert(string operation, Exception error, string target) : this()
    {
        Title = operation;
        Heading.Text = operation + " could not be completed";
        Target.Text = target;
        Target.IsVisible = target.Length > 0;
        if (error is OperationFailure failure)
        {
            Summary.Text = failure.Summary;
            Guidance.Text = failure.Guidance;
        }
        else
        {
            // Preserve useful validation and partial-write context from outer errors.
            Summary.Text = error.Message;
            Guidance.Text = "Review the selected device and settings. Copy the details if you need help troubleshooting.";
        }
        DetailsText.Text = Details(operation, error, target);
        var message = error is OperationFailure engineFailure ? engineFailure.TechnicalDetails : error.Message;
        localNetworkSendFailed = OperatingSystem.IsMacOS() && message.Contains("write udp", StringComparison.OrdinalIgnoreCase)
            && message.Contains("sendto: no route to host", StringComparison.OrdinalIgnoreCase);
        if (localNetworkSendFailed)
        {
            Summary.Text = "macOS could not send the request to the device.";
            Guidance.Text = "If macOS is asking for Local Network access, finish the prompt. You can check Workbench in System Settings → Privacy & Security → Local Network. Also check the selected interface and the route to the device.";
        }
        MaxHeight = Math.Max(240, Math.Min(720, (Screens.Primary?.WorkingArea.Height ?? 760) / (Screens.Primary?.Scaling ?? 1) - 40));
    }

    internal static string Details(string operation, Exception error, string target = "")
    {
        var text = $"Go BACnet Workbench {typeof(OperationAlert).Assembly.GetName().Version?.ToString(3)}\nOperation: {operation}";
        if (target.Length > 0)
            text += "\nTarget: " + target;
        for (Exception? current = error; current != null; current = current.InnerException)
        {
            text += "\n\n" + (current is OperationFailure failure ? failure.TechnicalDetails : current.Message);
        }
        return text;
    }

    internal void OfferReadRetry(bool canRetry) => RetryButton.IsVisible = canRetry && localNetworkSendFailed;
    private void RetryRead(object? sender, RoutedEventArgs e) => Close(true);

    private async void CopyDetails(object? sender, RoutedEventArgs e)
    {
        try
        {
            await Clipboard!.SetTextAsync(DetailsText.Text ?? "");
            CopyButton.Content = "Copied";
        }
        catch (ExternalException)
        {
            DetailsExpander.IsExpanded = true;
            DetailsText.SelectAll();
            DetailsText.Focus();
            CopyButton.Content = "Select details to copy";
        }
    }
    private void CloseAlert(object? sender, RoutedEventArgs e) => Close();
}
