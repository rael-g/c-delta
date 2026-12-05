namespace CDelta.Ir;

public readonly record struct Reference(TypeId Within, SourceSpan Span);
