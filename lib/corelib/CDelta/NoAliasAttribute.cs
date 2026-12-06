using System;

namespace CDelta;

/// <summary>Marks a pointer parameter as the only way the function reaches that memory; the C output carries <c>restrict</c>.</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class NoAliasAttribute : Attribute
{
}
