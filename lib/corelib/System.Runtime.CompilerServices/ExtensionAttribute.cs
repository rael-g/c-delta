namespace System.Runtime.CompilerServices;

/// <summary>Marks an extension method, as the C# compiler requires.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Assembly)]
public sealed class ExtensionAttribute : Attribute
{
}
