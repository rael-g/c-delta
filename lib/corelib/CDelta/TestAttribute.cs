using System;

namespace CDelta;

/// <summary>Marks a static method as a test, compiled only by <c>cdc test</c>.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TestAttribute : Attribute
{
}
