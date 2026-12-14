using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
#if WINDOWS
using System.Windows;
#endif

namespace BACnetExplorer;

internal sealed record FileChoice(string Device, string Id, string Name)
{
    public override string ToString() =>
        $"{(string.IsNullOrWhiteSpace(Name) ? "Unnamed file" : Name)} · File instance {Id[3..]} ({Id})";

    internal static FileChoice[] List(Peer? peer, IEnumerable<ObjectRow> objects) =>
        peer == null ? [] : objects.Where(item => item.Owner == peer && item.Object.StartsWith("10:", StringComparison.Ordinal))
            .Select(item => new FileChoice(peer.Key, item.Object, item.Name)).ToArray();

    internal (string Summary, bool? Records, bool ReadOnly) Details(IEnumerable<PropertyRow> rows)
    {
        var current = rows.Where(r => r.Device == Device && r.Object == Id && r.Index == null && r.Error.Length == 0).ToList();
        string Field(string key)
        {
            var row = current.FirstOrDefault(r => r.Property == key);
            return string.IsNullOrEmpty(row?.EditorValue) ? row?.Value ?? "" : row.EditorValue;
        }
        var size = ulong.TryParse(Field("file-size"), NumberStyles.None, CultureInfo.InvariantCulture, out var bytes)
            ? $"{bytes:N0} bytes" : "Size unavailable";
        var type = Field("file-type");
        bool? records = Field("file-access-method") switch
        {
            "0" or "enumerated:0" => true,
            "1" or "enumerated:1" => false,
            _ => null
        };
        var access = records switch
        {
            true => "Record access",
            false => "Stream access",
            _ => "Access method unknown"
        };
        var readOnly = Field("read-only") == "true";
        return ($"{size} · Reported type: {(string.IsNullOrWhiteSpace(type) ? "unavailable" : type)} · {access}" +
            (readOnly ? " · Read-only" : ""), records, readOnly);
    }

    internal static string Detect(ReadOnlySpan<byte> sample, bool complete)
    {
        if (sample.IsEmpty)
            return complete ? "Empty file" : "No sample available";
        if (sample.StartsWith("%PDF-"u8))
            return "PDF";
        if (sample.StartsWith("PK\x03\x04"u8) || sample.StartsWith("PK\x05\x06"u8))
            return "ZIP container";
        if (sample.StartsWith(new byte[] { 0x1f, 0x8b, 0x08 }))
            return "Gzip";
        if (sample.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10 }))
            return "PNG image";
        if (sample.StartsWith(new byte[] { 0xff, 0xd8, 0xff }))
            return "JPEG image";
        if (sample.StartsWith("GIF87a"u8) || sample.StartsWith("GIF89a"u8))
            return "GIF image";
        if (sample.StartsWith(Encoding.Unicode.Preamble) || sample.StartsWith(Encoding.BigEndianUnicode.Preamble))
            return "Likely UTF-16 text (byte order mark)";
        try
        {
            // A bounded prefix can end inside a UTF-8 character.
            var decoder = new UTF8Encoding(false, true).GetDecoder();
            var chars = new char[sample.Length];
            var count = decoder.GetChars(sample, chars, complete);
            if (count > 0 && !chars.Take(count).Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')))
                return "Likely UTF-8 or ASCII text";
        }
        catch (DecoderFallbackException) { }
        return "Unknown or binary data";
    }
}

public partial class MainWindow
{
    private bool updatingFiles;
    private FileChoice? selectedFile;

    private void InitializeFiles()
    {
        SetFile(null);
        FileObject.SelectionChanged += async (_, _) =>
        {
            if (updatingFiles)
                return;
            SetFile(FileObject.SelectedItem as FileChoice);
            if (selectedFile != null && !busy)
                await ReadFileDetails();
        };
        RecordMode.Click += (_, _) => StreamFormat.IsEnabled = RecordMode.IsChecked != true;
    }

    private void RefreshFiles(string? preferred = null)
    {
        var choices = FileChoice.List(connected ? selectedPeer : null, objects);
        var next = choices.FirstOrDefault(f => f.Id == preferred) ??
            choices.FirstOrDefault(f => f.Device == selectedFile?.Device && f.Id == selectedFile.Id);
        updatingFiles = true;
        try
        {
            FileObject.ItemsSource = choices;
            FileObject.SelectedItem = next;
            FileObject.IsEnabled = !busy && choices.Length > 0;
        }
        finally { updatingFiles = false; }
        if (next?.Device != selectedFile?.Device || next?.Id != selectedFile?.Id || next == null)
            SetFile(next);
        selectedFile = next;
    }

    private void SetFile(FileChoice? choice)
    {
        selectedFile = choice;
        FileOffset.Text = "0";
        FileProgress.Text = "";
        RecordMode.IsChecked = false;
        RecordMode.IsEnabled = true;
        StreamFormat.SelectedIndex = 0;
        StreamFormat.IsEnabled = true;
        FileSample.Text = "";
        FileDetails.Text = choice != null ? "Size unavailable · Refresh details to read file information." :
            !connected || selectedPeer == null ? "Select a device in Explorer." :
            FileObject.ItemsSource is FileChoice[] { Length: > 0 } ? "Select a file to see its size and type." : "No File objects in the current inventory. Refresh objects in Explorer.";
        FileRefresh.IsEnabled = FileCheck.IsEnabled = FileDownloadButton.IsEnabled = FileUploadButton.IsEnabled = choice != null;
    }

    private FileChoice CurrentFile(Peer peer)
    {
        if (FileObject.SelectedItem is not FileChoice choice || choice.Device != peer.Key ||
            !objects.Any(item => item.Owner == peer && item.Object == choice.Id))
            throw new InvalidOperationException("Select a File object from this device's current inventory.");
        return choice;
    }

    private void ShowFileDetails(FileChoice choice, IEnumerable<PropertyRow> rows)
    {
        if (selectedFile != choice)
            return;
        var info = choice.Details(rows);
        FileDetails.Text = info.Summary;
        FileUploadButton.IsEnabled = !info.ReadOnly;
        if (info.Records.HasValue)
            RecordMode.IsChecked = info.Records.Value;
        RecordMode.IsEnabled = !info.Records.HasValue;
        StreamFormat.IsEnabled = RecordMode.IsChecked != true;
    }

    private async void RefreshFileDetails(object? sender, RoutedEventArgs e) => await ReadFileDetails();

    private Task ReadFileDetails() => Run("Read file details", async () =>
    {
        var file = CurrentFile(CurrentPeer);
        FileSample.Text = "";
        FileDetails.Text = "Size unavailable · Reading file details…";
        try
        {
            var result = await Engine.Call("read", new
            {
                device = file.Device,
                selections = new[] { "file-size", "file-type", "file-access-method", "read-only" }
                    .Select(property => new { @object = file.Id, property })
            });
            ShowFileDetails(file, Rows(result));
        }
        catch
        {
            if (file == selectedFile)
                FileDetails.Text = "Size unavailable · File details could not be read.";
            throw;
        }
    });

    private async void CheckContents(object? sender, RoutedEventArgs e) => await Run("Check file contents", async () =>
    {
        var peer = CurrentPeer;
        var file = CurrentFile(peer);
        FileSample.Text = "";
        var recordMode = RecordMode.IsChecked == true;
        var result = await Engine.Call("file-read", new
        {
            device = peer.Key,
            @object = file.Id,
            offset = 0,
            recordMode,
            fileCount = recordMode ? 1 : Math.Clamp(peer.MaxApdu - 80, 32, 1024)
        });
        if (result.GetProperty("offset").GetInt64() != 0)
            throw new IOException("File sample did not start at the beginning.");
        var encoded = result.GetProperty(recordMode ? "records" : "data");
        if (recordMode)
            encoded = encoded.ValueKind == JsonValueKind.Array ? encoded.EnumerateArray().FirstOrDefault() : default;
        var bytes = encoded.ValueKind == JsonValueKind.String ? Convert.FromBase64String(encoded.GetString()!) : [];
        if (file != selectedFile || cancelRequested)
            return;
        var length = Math.Min(bytes.Length, 1024);
        var complete = length == bytes.Length && result.GetProperty("eof").GetBoolean() && !recordMode;
        var kind = FileChoice.Detect(bytes.AsSpan(0, length), complete);
        FileSample.Text = $"Sample · {kind} · {length:N0} bytes checked. A sample cannot verify the entire file.";
    });
}
