namespace System.Numerics;

/// <summary>The <c>-</c> operator for generic code.</summary>
public interface ISubtractionOperators<TSelf, TOther, TResult>
    where TSelf : ISubtractionOperators<TSelf, TOther, TResult>
{
    /// <summary>Returns <c>left</c> minus <c>right</c>.</summary>
    static abstract TResult operator -(TSelf left, TOther right);

    /// <summary>Returns <c>left</c> minus <c>right</c>, panicking on overflow.</summary>
    static virtual TResult operator checked -(TSelf left, TOther right) => throw null;
}
