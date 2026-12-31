using CDelta.Ir;

namespace CDelta.Core.Comptime;

public sealed record ReflectedProperty(ReflectedMethod Declared, bool HasGetter, bool HasSetter);
