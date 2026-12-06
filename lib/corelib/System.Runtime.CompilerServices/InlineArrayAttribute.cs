namespace System.Runtime.CompilerServices;

/// <summary>Makes a struct with one field a fixed array of that field.</summary>
[AttributeUsage(AttributeTargets.Struct, AllowMultiple = false)]
public sealed class InlineArrayAttribute : Attribute
{
    /// <summary>Gives the array <c>length</c> elements.</summary>
    public InlineArrayAttribute(int length)
    {
        Length = length;
    }

    /// <summary>The number of elements.</summary>
    public int Length { get; }
}
