namespace System.Collections.Generic;

/// <summary>Compares values of <c>T</c> for equality and hashes them.</summary>
public interface IEqualityComparer<T>
{
    /// <summary>Returns whether <c>x</c> and <c>y</c> are equal.</summary>
    bool Equals(T x, T y);

    /// <summary>Returns a hash code of <c>obj</c>, equal for values that are equal.</summary>
    int GetHashCode(T obj);
}
