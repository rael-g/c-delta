using CDelta.Ir;

namespace CDelta.Core.Comptime;

public sealed record ReflectedMethod(string Name, bool IsStatic, TypeId Return, IReadOnlyList<ReflectedParameter> Parameters, IdRange Attributes, SourceSpan Span);
