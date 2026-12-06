namespace System.Numerics;

/// <summary>The base of the numbers of generic math: the arithmetic operators and the constants <c>Zero</c> and <c>One</c>.</summary>
public interface INumberBase<TSelf> :
    IAdditionOperators<TSelf, TSelf, TSelf>,
    ISubtractionOperators<TSelf, TSelf, TSelf>,
    IMultiplyOperators<TSelf, TSelf, TSelf>,
    IDivisionOperators<TSelf, TSelf, TSelf>,
    IEqualityOperators<TSelf, TSelf, bool>,
    IAdditiveIdentity<TSelf, TSelf>,
    IMultiplicativeIdentity<TSelf, TSelf>
    where TSelf : INumberBase<TSelf>
{
    /// <summary>The value one.</summary>
    static abstract TSelf One { get; }

    /// <summary>The value zero.</summary>
    static abstract TSelf Zero { get; }
}
