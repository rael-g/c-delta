namespace System.Runtime.CompilerServices;

/// <summary>Makes <c>stackalloc</c> leave its memory uninitialized in the marked scope.</summary>
[AttributeUsage(AttributeTargets.Module | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method, Inherited = false)]
public sealed class SkipLocalsInitAttribute : Attribute
{
}
