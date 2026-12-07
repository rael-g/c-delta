namespace CDelta.Ir;

public readonly record struct InterfaceDecl(StringId Key, StringId Name, SourceSpan Span, IdRange TypeParams, IdRange Methods, IdRange Bases = default, StringId? Namespace = null, bool Partial = false, TypeId? Declaring = null, bool Thin = false);
