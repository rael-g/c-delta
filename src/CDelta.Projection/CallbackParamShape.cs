namespace CDelta.Projection;

public struct CallbackParamShape
{
    public CallbackParamRole Role;
    public int Count;
    public bool ConstPointee;
    public bool Optional;
    public int Table;
    public int Owner;
    public bool Pointer;
    public bool Owned;
    public string? Name;
}
