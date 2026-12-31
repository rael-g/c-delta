namespace CDelta.Ir;

public readonly record struct FieldDecl(StringId Name, TypeId Type, IdRange Attributes, int BitWidth, int Offset, int BitOffset, SourceSpan? Span = null)
{
    public const int NoOffset = -1;

    public const int NoBits = 0;

    public const int NoBitOffset = -1;
}
