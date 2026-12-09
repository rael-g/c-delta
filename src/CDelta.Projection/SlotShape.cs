using CDelta.Ir;

namespace CDelta.Projection;

public sealed class SlotShape
{
    public required string Field { get; init; }

    public required string Method { get; init; }

    public required TypeId Type { get; init; }

    public required int ObjectIndex { get; init; }

    public required bool Optional { get; init; }

    public required FunctionShape Shape { get; init; }

    public string ReverseRefusal { get; init; } = string.Empty;
}
