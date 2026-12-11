using System.IO;
using BACnetExplorer;

internal static class OperationAlertChecks
{
    internal static void Run()
    {
        var error = new OperationFailure("range",
            "This device does not recognize requests to read a range of list or log entries (ReadRange).",
            "Use Read properties for point values. Reading stored history requires a device that supports ReadRange.",
            "remote BACnet Reject reason 9 (invoke 115)");
        var alert = new OperationAlert("Read range", error, "Example device at 192.168.68.50 / Trend Log 1 / log-buffer");
        var details = alert.FindControl<Expander>("DetailsExpander")!;
        if (details.IsExpanded || (alert.FindControl<TextBlock>("Summary")!).Text!.Contains("invoke")
            || !(alert.FindControl<TextBlock>("Guidance")!).Text!.Contains("Read properties")
            || !(alert.FindControl<TextBox>("DetailsText")!).Text!.Contains("reason 9 (invoke 115)"))
            throw new InvalidOperationException("Alert mixes user guidance with protocol details or loses diagnostics.");
        var outer = new IOException("Stopped after 1/3 acknowledgements. Earlier changes remain applied.", error);
        var wrapped = new OperationAlert("Bulk write", outer, "Example device");
        if (!(wrapped.FindControl<TextBlock>("Summary")!).Text!.Contains("1/3")
            || !OperationAlert.Details("Bulk write", outer).Contains("invoke 115"))
            throw new InvalidOperationException("Partial-result context was lost.");
        Console.WriteLine("PASS: operation details, guidance and partial write context.");
    }
}
