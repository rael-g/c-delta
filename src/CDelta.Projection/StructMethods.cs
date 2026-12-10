namespace CDelta.Projection;

public sealed class StructMethods(string key)
{
    public string Key { get; } = key;

    public List<SlotShape> Methods { get; } = [];
}
