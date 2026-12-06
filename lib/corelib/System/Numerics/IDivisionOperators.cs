namespace System.Numerics;

/// <summary>The <c>/</c> operator for generic code.</summary>
public interface IDivisionOperators<TSelf, TOther, TResult>
    where TSelf : IDivisionOperators<TSelf, TOther, TResult>
{
    /// <summary>Returns <c>left</c> divided by <c>right</c>.</summary>
    static abstract TResult operator /(TSelf left, TOther right);

    /// <summary>Returns <c>left</c> divided by <c>right</c>, panicking on overflow.</summary>
    static virtual TResult operator checked /(TSelf left, TOther right) => throw null;
}
