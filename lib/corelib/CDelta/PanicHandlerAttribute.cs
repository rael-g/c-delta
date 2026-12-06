using System;

namespace CDelta;

/// <summary>Replaces the panic handler of the program with a static method that does not return; only one may exist.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PanicHandlerAttribute : Attribute
{
}
