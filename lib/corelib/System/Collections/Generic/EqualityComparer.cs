namespace System.Collections.Generic;

public struct EqualityComparer<T>
{
    public static EqualityComparer<T> Default => default;

    public bool Equals(T x, T y) => throw null;
}
