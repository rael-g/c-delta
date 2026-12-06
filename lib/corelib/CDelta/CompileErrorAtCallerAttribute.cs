using System;

namespace CDelta;

/// <summary>Makes a compile error reached in the method be reported at each call to it.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class CompileErrorAtCallerAttribute : Attribute
{
}
