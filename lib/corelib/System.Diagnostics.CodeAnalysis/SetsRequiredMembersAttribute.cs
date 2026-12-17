namespace System.Diagnostics.CodeAnalysis;

/// <summary>Marks a constructor as setting every required member of its type.</summary>
[AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
public sealed class SetsRequiredMembersAttribute : Attribute
{
}
