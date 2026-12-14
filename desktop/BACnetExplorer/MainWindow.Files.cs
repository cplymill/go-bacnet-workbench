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

    internal (string Summary, bool? Records, bool ReadOnly, string ReportedType) Details(IEnumerable<PropertyRow> rows)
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
            (readOnly ? " · Read-only" : ""), records, readOnly, type);
    }
}

internal sealed record FileDownload(string Description, string Extension)
{
    internal string Name => $"bacnet-file.{Extension}";
    internal string Filter => $"{Description}|*.{Extension}|All files|*.*";

    // A suffix may look like text even when the missing header identifies a binary file.
    internal static FileDownload ForStream(ReadOnlySpan<byte> bytes, long start, string reportedType) =>
        start == 0 ? Detect(bytes, true, reportedType) : new("Partial file", "bin");

    internal static FileDownload Detect(ReadOnlySpan<byte> sample, bool complete, string reportedType = "")
    {
        if (sample.IsEmpty)
            return new(complete ? "Empty file" : "No sample available", "bin");
        if (sample.StartsWith("%PDF-"u8))
            return new("PDF", "pdf");
        if (sample.StartsWith("PK\x03\x04"u8) || sample.StartsWith("PK\x05\x06"u8))
            return new("ZIP container", "zip");
        if (sample.StartsWith(new byte[] { 0x1f, 0x8b, 0x08 }))
            return new("Gzip", "gz");
        if (sample.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10 }))
            return new("PNG image", "png");
        if (sample.StartsWith(new byte[] { 0xff, 0xd8, 0xff }))
            return new("JPEG image", "jpg");
        if (sample.StartsWith("GIF87a"u8) || sample.StartsWith("GIF89a"u8))
            return new("GIF image", "gif");

        // Validate all downloaded text, even if Check contents saw only a printable prefix.
        // A preview can end in the middle of a character.
        var little = sample.StartsWith(Encoding.Unicode.Preamble);
        var big = sample.StartsWith(Encoding.BigEndianUnicode.Preamble);
        Encoding encoding = little || big ? new UnicodeEncoding(big, true, true) : new UTF8Encoding(true, true);
        if (sample.StartsWith(encoding.Preamble))
            sample = sample[encoding.Preamble.Length..];
        try
        {
            var chars = new char[encoding.GetMaxCharCount(sample.Length)];
            var count = encoding.GetDecoder().GetChars(sample, chars, complete);
            var text = chars.AsSpan(0, count);
            foreach (var ch in text)
                if (char.IsControl(ch) && ch is not ('\r' or '\n' or '\t'))
                    return new("Unknown or binary data", "bin");
            if (!text.IsEmpty)
            {
                var type = reportedType.Split(';', 2)[0].Trim().ToLowerInvariant();
                if (type is "csv" or ".csv" or "text/csv" or "application/csv" || LooksLikeCsv(text))
                    return new("Likely CSV text", "csv");
                return new(little || big ? "Likely UTF-16 text" : "Likely UTF-8 or ASCII text", "txt");
            }
        }
        catch (DecoderFallbackException) { }
        return new("Unknown or binary data", "bin");
    }

    // Require consistent multi-column rows. Ignore commas and newlines in quoted fields.
    private static bool LooksLikeCsv(ReadOnlySpan<char> text)
    {
        int rows = 0, expected = 0, commas = 0;
        bool quoted = false, hasData = false;
        foreach (var ch in text)
        {
            if (ch == '"')
                quoted = !quoted;
            if (!quoted && ch is '\r' or '\n')
            {
                if (!hasData)
                    continue;
                if (commas == 0 || (rows > 0 && commas != expected))
                    return false;
                expected = commas;
                rows++;
                commas = 0;
                hasData = false;
                continue;
            }
            hasData = true;
            if (!quoted && ch == ',')
                commas++;
        }
        return !quoted && rows >= 1 && (hasData ? commas == expected : rows >= 2);
    }
}

public partial class MainWindow
{
    private bool updatingFiles;
    private FileChoice? selectedFile;
    private string reportedFileType = "";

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
        reportedFileType = "";
        FileOffset.Text = "0";
        FileProgress.Text = "";
        RecordMode.IsChecked = false;
        RecordMode.IsEnabled = true;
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
        reportedFileType = info.ReportedType;
        FileDetails.Text = info.Summary;
        FileUploadButton.IsEnabled = !info.ReadOnly;
        if (info.Records.HasValue)
            RecordMode.IsChecked = info.Records.Value;
        RecordMode.IsEnabled = !info.Records.HasValue;
    }

    private async void RefreshFileDetails(object? sender, RoutedEventArgs e) => await ReadFileDetails();

    private Task ReadFileDetails() => Run("Read file details", async () =>
    {
        var file = CurrentFile(CurrentPeer);
        FileSample.Text = "";
        reportedFileType = "";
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
        var kind = FileDownload.Detect(bytes.AsSpan(0, length), complete, reportedFileType);
        FileSample.Text = $"Sample · {kind.Description} · {length:N0} bytes checked. A sample cannot verify the entire file.";
    });

    private async Task DownloadTo(Func<string, string, Task<string>> choosePath)
    {
        var peer = CurrentPeer;
        var file = CurrentFile(peer);
        var id = file.Id;
        var start = Integer(FileOffset, 0, int.MaxValue);
        long offset = start;
        var recordMode = RecordMode.IsChecked == true;
        var reportedType = reportedFileType;
        var recordPath = recordMode ? await choosePath("bacnet-records.json", "Base64 records JSON|*.json") : null;
        using var stream = new MemoryStream();
        var records = new List<string>();
        long total = 0;
        for (var blocks = 0; blocks < 65536; blocks++)
        {
            if (cancelRequested)
                throw new OperationCanceledException("File download canceled. No output file was committed.");
            var result = await Engine.Call("file-read", new
            {
                device = peer.Key,
                @object = id,
                offset,
                recordMode,
                fileCount = recordMode ? 1 : Math.Clamp(peer.MaxApdu - 80, 32, 1024)
            });
            if (result.GetProperty("offset").GetInt64() != offset)
                throw new IOException("File response offset did not match the request.");
            long progress;
            if (recordMode)
            {
                var data = result.GetProperty("records");
                progress = data.ValueKind == JsonValueKind.Array ? data.GetArrayLength() : 0;
                if (progress > 0)
                    foreach (var record in data.EnumerateArray())
                    {
                        var text = record.GetString() ?? "";
                        total += Convert.FromBase64String(text).Length;
                        records.Add(text);
                    }
            }
            else
            {
                var data = Convert.FromBase64String(result.GetProperty("data").GetString() ?? "");
                progress = data.Length;
                total += data.Length;
                stream.Write(data);
            }
            if (total > 16 * 1024 * 1024)
                throw new IOException("Download exceeds the 16 MiB transfer limit.");
            FileProgress.Text = $"Received {total:N0} bytes · offset {offset} · block {blocks + 1}";
            if (result.GetProperty("eof").GetBoolean())
            {
                if (cancelRequested || closing)
                    throw new OperationDeclinedException();
                var path = recordPath;
                if (path != null)
                    SaveAtomic(path, JsonSerializer.Serialize(records));
                else
                {
                    var bytes = stream.ToArray();
                    var format = FileDownload.ForStream(bytes, start, reportedType);
                    FileProgress.Text = $"Received {total:N0} bytes · {format.Description}. Choose where to save.";
                    try
                    {
                        path = await choosePath(format.Name, format.Filter);
                    }
                    catch (OperationCanceledException)
                    {
                        FileProgress.Text = "Download canceled. No file was saved.";
                        throw;
                    }
                    if (cancelRequested || closing)
                        throw new OperationDeclinedException();
                    SaveBytesAtomic(path, bytes);
                }
                FileProgress.Text = $"Saved {total:N0} bytes to {path}. Download is a sequence of reads; a changing peer file is not an atomic snapshot.";
                return;
            }
            if (progress == 0)
                throw new IOException("File read made no progress before EOF.");
            offset += progress;
        }
        throw new IOException("Download exceeds 65,536 blocks.");
    }
}
