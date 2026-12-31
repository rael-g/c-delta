using CDelta.Ir;

namespace CDelta.Core.Comptime;

public sealed record ReflectedMethod(string Name, bool IsStatic, TypeId Return, IReadOnlyList<ReflectedParameter> Parameters, IdRange Attributes, SourceSpan Span)
{
    public MemberVisibility Visibility { get; init; }

    public bool ReturnsRef { get; init; }
}
