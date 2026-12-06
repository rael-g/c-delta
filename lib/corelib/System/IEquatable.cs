namespace System;

/// <summary>The contract of a type that compares with another <c>T</c> for equality.</summary>
public interface IEquatable<T>
{
    /// <summary>Returns whether this value equals <c>other</c>.</summary>
    bool Equals(T other);
}
