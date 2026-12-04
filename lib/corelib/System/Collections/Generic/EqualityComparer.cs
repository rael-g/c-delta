namespace System.Collections.Generic;

public struct EqualityComparer<T> : IEqualityComparer<T>
{
    public static EqualityComparer<T> Default => default;

    public bool Equals(T x, T y) => throw null;

    public int GetHashCode(T obj) => throw null;
}
