namespace CDelta.Ir;

public readonly record struct StructDecl(
    StringId Key,
    StringId Name,
    SourceSpan Span,
    Origin Origin,
    IdRange Attributes,
    IdRange Fields,
    StructLayoutKind Layout,
    int Pack,
    int MinSize,
    int Size,
    int Alignment,
    IdRange TypeParams = default,
    int MinAlign = 0,
    StringId ExportName = default,
    StringId? Namespace = null,
    bool Partial = false,
    TypeId? Declaring = null)
{
    public const int NotComputed = -1;
}
