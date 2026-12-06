namespace System.Runtime.CompilerServices;

/// <summary>Makes an optional string parameter receive the path of the source file of the call.</summary>
[AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
public sealed class CallerFilePathAttribute : Attribute
{
}
