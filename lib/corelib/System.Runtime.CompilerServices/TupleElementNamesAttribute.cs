using System;

namespace System.Runtime.CompilerServices;

/// <summary>Records the element names of a tuple type, as the C# compiler emits.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Parameter | AttributeTargets.ReturnValue | AttributeTargets.Event, Inherited = false)]
public sealed class TupleElementNamesAttribute : Attribute
{
    /// <summary>Records <c>transformNames</c>.</summary>
    public TupleElementNamesAttribute(string[] transformNames)
    {
    }
}
