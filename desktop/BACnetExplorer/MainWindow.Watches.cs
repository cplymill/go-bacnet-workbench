namespace BACnetExplorer;

public partial class MainWindow
{
    private async Task<Watch> AddWatch(Peer peer, string id, string property, uint? index)
    {
        var normalized = Decode<List<PropertyRow>>(await Engine.Call("normalize", new
        {
            selections = new[] { new { @object = id, property, index } }
        }))[0];
        var watch = new Watch { Device = peer.Key, Caption = peer.Caption, Object = normalized.Object, Property = normalized.Property, Index = normalized.Index };
        var existing = watches.FirstOrDefault(w => w.Identity == watch.Identity);
        if (existing != null)
            return existing;
        if (watches.Count >= 64)
            throw new InvalidOperationException("The watch limit is 64.");
        watches.Add(watch);
        dirty = true;
        return watch;
    }

    private async Task AddSelectedWatches()
    {
        var peer = selectedPeer;
        var points = ObjectGrid.SelectedItems.OfType<ObjectRow>()
            .Where(row => !row.Object.StartsWith("8:", StringComparison.Ordinal) && row.Owner?.Key == peer?.Key)
            .Select(row => row.Object).ToArray();
        if (points.Length == 0)
        {
            Status.Text = "Select one or more points in Explorer, then click Watch selected.";
            return;
        }

        // A point click starts a property read. Preserve the clicked selection until it finishes.
        if (busy && operationDone is { } active)
            await active.Task;
        if (closing)
            return;
        if (!connected || peer == null || selectedPeer != peer)
        {
            Status.Text = "Connect and select the device's points in Explorer to add a watch.";
            return;
        }
        await Run("Add watches", async () =>
        {
            Watch? first = null;
            foreach (var id in points)
            {
                var watch = await AddWatch(peer, id, "present-value", null);
                first ??= watch;
            }
            Tabs.SelectedItem = WatchTab;
            WatchGrid.SelectedItem = first;
            if (first != null)
            {
#if WINDOWS
                WatchGrid.ScrollIntoView(first);
#else
                WatchGrid.ScrollIntoView(first, null);
#endif
            }
            Status.Text = $"{watches.Count} watches configured.";
        });
    }
}
