namespace System;

/// <summary>Makes an enum a non-exhaustive bit set.</summary>
[AttributeUsage(AttributeTargets.Enum, Inherited = false)]
public sealed class FlagsAttribute : Attribute
{
}
