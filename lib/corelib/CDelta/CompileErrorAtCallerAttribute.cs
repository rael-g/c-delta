using System;

namespace CDelta;

[AttributeUsage(AttributeTargets.Method)]
public sealed class CompileErrorAtCallerAttribute : Attribute
{
}
