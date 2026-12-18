namespace System.Numerics;

/// <summary>The <c>*</c> operator for generic code.</summary>
public interface IMultiplyOperators<TSelf, TOther, TResult>
    where TSelf : IMultiplyOperators<TSelf, TOther, TResult>
{
    /// <summary>Returns the product of <c>left</c> and <c>right</c>.</summary>
    static abstract TResult operator *(TSelf left, TOther right);

    /// <summary>Returns the product of <c>left</c> and <c>right</c>, panicking on overflow.</summary>
    static virtual TResult operator checked *(TSelf left, TOther right) => throw null;
}
