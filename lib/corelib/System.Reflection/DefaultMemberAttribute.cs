using System;

namespace System.Reflection;

/// <summary>Names the member that is the default indexer of a type, as C# emits for an indexer.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface, Inherited = true)]
public sealed class DefaultMemberAttribute : Attribute
{
    /// <summary>Names the default member <c>memberName</c>.</summary>
    public DefaultMemberAttribute(string memberName)
    {
    }
}
