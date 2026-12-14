using System.IO;
using System.Text.Json;
#if WINDOWS
using System.Windows;
using Microsoft.Win32;
#endif

namespace BACnetExplorer;

public partial class MainWindow
{
    private async Task<List<PropertyRow>> Capture(bool full)
    {
        var peer = CurrentPeer;
        var summary = SnapshotSummary.Text;
        try
        {
            if (full)
                return await Snapshot.CaptureFull(Engine, peer.Key, () => cancelRequested,
                    (index, count) => SnapshotSummary.Text = $"Full device · Reading object {index:N0} of {count:N0} · {peer.Caption}");
            var result = await LoadInventory(peer);
            return await Snapshot.Capture(Engine, peer.Key, result, () => cancelRequested);
        }
        finally { SnapshotSummary.Text = summary; }
    }

    private static string SnapshotInfo(List<PropertyRow> rows)
    {
        var limited = rows.Where(row => row.LimitedEnumeration).Select(row => row.Object).Distinct().Count();
        var coverage = limited > 0 ? $" · Limited enumeration on {limited:N0} objects" : "";
        var last = rows.Max(row => row.At);
        var stamp = last == default ? "" : $" · {last.LocalDateTime:g}";
        return $"{Snapshot.Mode(rows)} · {rows.Select(row => row.Object).Distinct().Count():N0} objects · {rows.Count:N0} observations · {rows.Count(row => row.Error.Length > 0):N0} read errors{coverage}{stamp}";
    }

    private void SetBaseline(List<PropertyRow> rows)
    {
        Snapshot.Validate(rows);
        baseline = rows;
        CaptureMode.SelectedIndex = Snapshot.IsFull(rows) ? 1 : 0;
        differences = [];
        DifferenceGrid.ItemsSource = differences;
        ExportDiffButton.IsEnabled = false;
        SnapshotSummary.Text = rows.Count == 0 ? "No baseline captured." : $"Baseline · {SnapshotInfo(rows)} · {rows[0].Device}";
    }

    private async void CaptureBaseline(object? sender, RoutedEventArgs e) => await Run("Capture baseline", async () =>
    {
        var rows = await Capture(CaptureMode.SelectedIndex == 1);
        SetBaseline(rows);
        dirty = true;
    });

    private void RequireBaseline()
    {
        if (baseline.Count == 0)
            throw new InvalidOperationException("Capture or load a baseline first.");
    }

    private void CompareSnapshot(List<PropertyRow> comparison, string source)
    {
        var changes = Snapshot.Compare(baseline, comparison);
        differences = changes;
        DifferenceGrid.ItemsSource = differences;
        ExportDiffButton.IsEnabled = true;
        var count = differences.Count == 1 ? "1 difference" : $"{differences.Count:N0} differences";
        SnapshotSummary.Text = $"{count} · {source} · {SnapshotInfo(comparison)} · {baseline[0].Device}" +
            (!Snapshot.IsFull(baseline) && !Snapshot.HasPriorities(baseline) ? " · Older baseline without priorities" : "");
    }

    private async void CompareLive(object? sender, RoutedEventArgs e) => await Run("Compare live", async () =>
    {
        RequireBaseline();
        if (CurrentPeer.Key != baseline[0].Device)
            throw new InvalidOperationException("Select the original device, address and route before comparing.");
        CompareSnapshot(await Capture(Snapshot.IsFull(baseline)), "Live");
    });

    private async void SaveBaseline(object? sender, RoutedEventArgs e) => await Run("Save baseline", async () =>
    {
        RequireBaseline();
        var name = Snapshot.IsFull(baseline) ? "full-device.json" : "baseline.json";
#if WINDOWS
        var path = SavePath(name, "JSON|*.json");
#else
        var path = await SavePath(name, "JSON|*.json");
#endif
        var rows = baseline;
        await Task.Run(() => SaveAtomic(path, WorkbenchExport.SaveDocument(rows, rows)));
    });

    private async Task<List<PropertyRow>> PickSnapshot()
    {
#if WINDOWS
        var dialog = new OpenFileDialog { Filter = "JSON|*.json" };
        if (dialog.ShowDialog(this) != true)
            throw new OperationDeclinedException();
        var path = dialog.FileName;
#else
        var path = await OpenPath("JSON|*.json");
#endif
        var text = await Task.Run(() => ReadBounded(path));
        var rows = JsonSerializer.Deserialize<List<PropertyRow>>(text, EngineClient.Json) ?? throw new InvalidDataException("Invalid baseline.");
        Snapshot.Validate(rows);
        if (rows.Count == 0)
            throw new InvalidDataException("This file contains no observations.");
        return rows;
    }

    private async void LoadBaseline(object? sender, RoutedEventArgs e) => await Run("Load baseline", async () =>
    {
        SetBaseline(await PickSnapshot());
        dirty = true;
    });

    private async void CompareFile(object? sender, RoutedEventArgs e) => await Run("Compare file", async () =>
    {
        RequireBaseline();
        CompareSnapshot(await PickSnapshot(), "Saved file");
    });

    private async void ExportDifferences(object? sender, RoutedEventArgs e) => await Run("Export differences", () =>
    {
        RequireBaseline();
        var rows = Snapshot.ExportRows(differences, baseline[0].Device, Snapshot.Mode(baseline));
#if WINDOWS
        ExportCsv("differences.csv", rows);
        return Task.CompletedTask;
#else
        return ExportCsv("differences.csv", rows);
#endif
    });
}
