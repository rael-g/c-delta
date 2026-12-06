using System.Numerics;

namespace System;

/// <summary>The <c>nuint</c> integer type.</summary>
public struct UIntPtr : IBinaryInteger<nuint>
{
    static nuint IAdditionOperators<nuint,nuint,nuint>.operator +(nuint left, nuint right) => throw null;

    static nuint ISubtractionOperators<nuint,nuint,nuint>.operator -(nuint left, nuint right) => throw null;

    static nuint IMultiplyOperators<nuint,nuint,nuint>.operator *(nuint left, nuint right) => throw null;

    static nuint IDivisionOperators<nuint,nuint,nuint>.operator /(nuint left, nuint right) => throw null;

    static bool IEqualityOperators<nuint, nuint, bool>.operator ==(nuint left, nuint right) => throw null;

    static bool IEqualityOperators<nuint, nuint, bool>.operator !=(nuint left, nuint right) => throw null;

    static bool IComparisonOperators<nuint, nuint, bool>.operator <(nuint left, nuint right) => throw null;

    static bool IComparisonOperators<nuint, nuint, bool>.operator >(nuint left, nuint right) => throw null;

    static bool IComparisonOperators<nuint, nuint, bool>.operator <=(nuint left, nuint right) => throw null;

    static bool IComparisonOperators<nuint, nuint, bool>.operator >=(nuint left, nuint right) => throw null;

    static nuint IAdditiveIdentity<nuint, nuint>.AdditiveIdentity => throw null;

    static nuint IMultiplicativeIdentity<nuint, nuint>.MultiplicativeIdentity => throw null;

    static nuint INumberBase<nuint>.One => throw null;

    static nuint INumberBase<nuint>.Zero => throw null;
}
