namespace System.Collections.Generic;

/// <summary>Compares values of <c>T</c> for equality and hashes them.</summary>
public struct EqualityComparer<T> : IEqualityComparer<T>
{
    /// <summary>The comparer for <c>T</c>.</summary>
    public static EqualityComparer<T> Default => default;

    /// <summary>Returns whether <c>x</c> and <c>y</c> are equal.</summary>
    public bool Equals(T x, T y) => throw null;

    /// <summary>Returns a hash code of <c>obj</c>.</summary>
    public int GetHashCode(T obj) => throw null;
}
