using System;

namespace CDelta;

/// <summary>Marks a static method as a test, compiled only by <c>cdc test</c>.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TestAttribute : Attribute
{
    /// <summary>Text the panic message of the test must contain; the test passes only by panicking with it.</summary>
    public string Panics { get; set; }
}
