namespace CDelta.Ir;

public readonly record struct EnumDecl(
    StringId Key,
    StringId Name,
    SourceSpan Span,
    Origin Origin,
    IdRange Attributes,
    TypeId Underlying,
    bool Exhaustive,
    IdRange Members,
    StringId ExportName,
    StringId? Namespace = null,
    bool Partial = false,
    TypeId? Declaring = null);
