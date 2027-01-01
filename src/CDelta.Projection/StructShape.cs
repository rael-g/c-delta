namespace CDelta.Projection;

public sealed class StructShape
{
    public required string Key { get; init; }

    public required string Name { get; init; }

    public int ContextTable { get; set; } = -1;

    public int ElementTable { get; set; } = -1;

    public List<StructFieldShape> Fields { get; } = [];
}
