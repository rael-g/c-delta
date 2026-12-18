namespace System.Numerics;

/// <summary>The equality operators for generic code.</summary>
public interface IEqualityOperators<TSelf, TOther, TResult>
    where TSelf : IEqualityOperators<TSelf, TOther, TResult>
{
    /// <summary>Returns whether <c>left</c> equals <c>right</c>.</summary>
    static abstract TResult operator ==(TSelf left, TOther right);

    /// <summary>Returns whether <c>left</c> differs from <c>right</c>.</summary>
    static abstract TResult operator !=(TSelf left, TOther right);
}
