namespace BACnetExplorer;

public sealed partial class Peer
{
    private DataGridCollectionView? deviceChildren;

    [System.Text.Json.Serialization.JsonIgnore]
    public DataGridCollectionView DeviceChildren =>
        deviceChildren ??= new DataGridCollectionView(Children) { Filter = item => item is Peer };
}
