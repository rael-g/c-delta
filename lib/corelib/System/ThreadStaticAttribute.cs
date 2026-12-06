namespace System;

/// <summary>Gives a static field one copy per thread.</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class ThreadStaticAttribute : Attribute
{
}
