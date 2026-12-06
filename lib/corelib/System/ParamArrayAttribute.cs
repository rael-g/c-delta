namespace System;

/// <summary>Marks a <c>params</c> parameter, as the C# compiler emits.</summary>
[AttributeUsage(AttributeTargets.Parameter, Inherited = true)]
public sealed class ParamArrayAttribute : Attribute
{
}
