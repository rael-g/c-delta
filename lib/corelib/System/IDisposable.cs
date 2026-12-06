namespace System;

/// <summary>The contract of <c>using</c>: <c>Dispose</c> runs when the scope exits.</summary>
public interface IDisposable
{
    /// <summary>Releases what the value holds.</summary>
    void Dispose();
}
