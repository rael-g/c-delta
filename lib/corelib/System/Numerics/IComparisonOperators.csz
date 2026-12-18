namespace System.Numerics;

/// <summary>The comparison operators for generic code.</summary>
public interface IComparisonOperators<TSelf, TOther, TResult> : IEqualityOperators<TSelf, TOther, TResult>
    where TSelf : IComparisonOperators<TSelf, TOther, TResult>
{
    /// <summary>Returns whether <c>left</c> is less than <c>right</c>.</summary>
    static abstract TResult operator <(TSelf left, TOther right);

    /// <summary>Returns whether <c>left</c> is greater than <c>right</c>.</summary>
    static abstract TResult operator >(TSelf left, TOther right);

    /// <summary>Returns whether <c>left</c> is less than or equal to <c>right</c>.</summary>
    static abstract TResult operator <=(TSelf left, TOther right);

    /// <summary>Returns whether <c>left</c> is greater than or equal to <c>right</c>.</summary>
    static abstract TResult operator >=(TSelf left, TOther right);
}
