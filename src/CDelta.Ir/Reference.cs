namespace CDelta.Ir;

public enum ReferenceRole
{
    Other,
    Declaration,
    Creation,
    LocalType,
    ParameterType,
    FieldType,
    ReturnType,
    TypeArgument,
}

public readonly record struct Reference(TypeId Within, SourceSpan Span, ReferenceRole Role = ReferenceRole.Other);
