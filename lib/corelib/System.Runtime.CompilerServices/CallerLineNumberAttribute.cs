namespace System.Runtime.CompilerServices;

/// <summary>Makes an optional int parameter receive the line of the call.</summary>
[AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
public sealed class CallerLineNumberAttribute : Attribute
{
}
