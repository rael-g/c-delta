using System;

namespace CDelta;

[AttributeUsage(AttributeTargets.Method)]
public sealed class CompilationHookAttribute : Attribute
{
}
