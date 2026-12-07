namespace System.Diagnostics.CodeAnalysis;

/// <summary>Lets a member of a struct return a reference to the struct itself or to its fields, which the C# compiler otherwise limits to the member's scope.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Parameter, Inherited = false)]
public sealed class UnscopedRefAttribute : Attribute
{
}
