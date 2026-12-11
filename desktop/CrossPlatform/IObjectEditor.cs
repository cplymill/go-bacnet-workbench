namespace BACnetExplorer;

internal interface IObjectEditor
{
    bool IsBusy
    {
        get;
    }
    string BindingKey
    {
        get;
    }
    Task<bool> CanLeave();
    event Action<bool>? WorkingChanged;
}
