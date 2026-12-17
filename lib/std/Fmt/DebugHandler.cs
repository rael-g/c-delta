using System.Runtime.CompilerServices;

namespace Std;

/// <summary>The interpolated string handler that formats to standard error.</summary>
[InterpolatedStringHandler]
public struct DebugHandler
{
    /// <summary>State of the implementation; not part of the contract.</summary>
    private _FmtSink _sink;

    /// <summary>Makes a handler that formats to standard error.</summary>
    public DebugHandler(int literalLength, int formattedCount)
    {
        _sink = _FmtSink.ToStream(Console.OpenStandardError());
    }

    /// <summary>Appends the literal <c>value</c>; returns false once a write has failed.</summary>
    public bool AppendLiteral(string value)
    {
        _sink.Append(value);
        return _sink.Succeeding();
    }

    /// <summary>Appends <c>value</c> formatted without specifier; returns false once a write has failed.</summary>
    [CompileErrorAtCaller]
    public bool AppendFormatted<T>(T value)
    {
        Values.Append(ref _sink, value, 0, ""u8);
        return _sink.Succeeding();
    }

    /// <summary>Appends <c>value</c> formatted with the constant specifier <c>format</c>; returns false once a write has failed.</summary>
    [CompileErrorAtCaller]
    public bool AppendFormatted<T>(T value, [Comptime] ReadOnlySpan<byte> format)
    {
        Values.Append(ref _sink, value, 0, format);
        return _sink.Succeeding();
    }

    /// <summary>Appends <c>value</c> padded with spaces to <c>alignment</c> characters, on the left when positive and on the right when negative; returns false once a write has failed.</summary>
    [CompileErrorAtCaller]
    public bool AppendFormatted<T>(T value, int alignment)
    {
        Values.Append(ref _sink, value, alignment, ""u8);
        return _sink.Succeeding();
    }

    /// <summary>Appends <c>value</c> formatted with the constant specifier <c>format</c> and padded to <c>alignment</c>; returns false once a write has failed.</summary>
    [CompileErrorAtCaller]
    public bool AppendFormatted<T>(T value, int alignment, [Comptime] ReadOnlySpan<byte> format)
    {
        Values.Append(ref _sink, value, alignment, format);
        return _sink.Succeeding();
    }

    /// <summary>Writes what is left and returns the first error.</summary>
    public Result Finish() => _sink.Finish();
}

static class DebugHandlerTests
{
    [Test]
    static Result ItWritesToStandardErrorWithoutFailing()
    {
        int value = 5;
        Debug.Print($"debug handler {value} {1.5:F1} {"x",3}\n");
        Debug.Print("plain\n"u8);
        return default;
    }
}
