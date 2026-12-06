using System;

namespace System.Runtime.InteropServices;

/// <summary>Marks a parameter passed by <c>in</c>.</summary>
[AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
public sealed class InAttribute : Attribute
{
}
