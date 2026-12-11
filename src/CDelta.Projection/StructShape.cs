namespace CDelta.Projection;

public sealed class StructShape
{
    public required string Key { get; init; }

    public required string Name { get; init; }

    public List<StructFieldShape> Fields { get; } = [];
}
