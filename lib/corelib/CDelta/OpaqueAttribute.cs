using System;

namespace CDelta;

/// <summary>Declares a struct of unknown size, like an incomplete C struct, that is used only behind pointers.</summary>
[AttributeUsage(AttributeTargets.Struct)]
public sealed class OpaqueAttribute : Attribute
{
}
