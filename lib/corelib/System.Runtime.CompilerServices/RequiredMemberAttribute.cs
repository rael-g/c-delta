namespace System.Runtime.CompilerServices;

/// <summary>Marks a field as required: every object initializer of its type must set it.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property, Inherited = false)]
public sealed class RequiredMemberAttribute : Attribute
{
}
