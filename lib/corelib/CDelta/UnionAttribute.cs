using System;

namespace CDelta;

/// <summary>Makes an interface a closed tagged union of the structs that implement it.</summary>
[AttributeUsage(AttributeTargets.Interface)]
public sealed class UnionAttribute : Attribute
{
}
