using CDelta.Ir;

namespace CDelta.Core.Comptime;

public sealed record ReflectedParameter(string Name, TypeId Type, bool IsComptime);
