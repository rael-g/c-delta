namespace System.Numerics;

/// <summary>The <c>+</c> operator for generic code.</summary>
public interface IAdditionOperators<TSelf, TOther, TResult>
    where TSelf : IAdditionOperators<TSelf, TOther, TResult>
{
    /// <summary>Returns the sum of <c>left</c> and <c>right</c>.</summary>
    static abstract TResult operator +(TSelf left, TOther right);

    /// <summary>Returns the sum of <c>left</c> and <c>right</c>, panicking on overflow.</summary>
    static virtual TResult operator checked +(TSelf left, TOther right) => throw null;
}
