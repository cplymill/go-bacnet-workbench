using System.Collections.ObjectModel;

namespace BACnetExplorer;

public sealed partial class Peer
{
    // The tree must receive only changes to routed devices. A filtered
    // DataGridCollectionView also emits removal indices for hidden objects.
    [System.Text.Json.Serialization.JsonIgnore]
    public ObservableCollection<Peer> DeviceChildren { get; } = [];
}
