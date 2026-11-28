using System;

namespace CDelta;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Field)]
public sealed class WeakAttribute : Attribute
{
}
