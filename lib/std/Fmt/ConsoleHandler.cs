using System.Runtime.CompilerServices;

namespace Std;

[InterpolatedStringHandler]
public struct ConsoleHandler
{
    public _FmtSink _sink;

    public ConsoleHandler(int literalLength, int formattedCount)
    {
        _sink = _FmtSink.ToStream(Console.OpenStandardOutput());
    }

    public bool AppendLiteral(string value)
    {
        _sink.Append(value);
        return _sink.Succeeding();
    }

    [CompileErrorAtCaller]
    public bool AppendFormatted<T>(T value)
    {
        Values.Append(ref _sink, value, 0, ""u8);
        return _sink.Succeeding();
    }

    [CompileErrorAtCaller]
    public bool AppendFormatted<T>(T value, [Comptime] ReadOnlySpan<byte> format)
    {
        Values.Append(ref _sink, value, 0, format);
        return _sink.Succeeding();
    }

    [CompileErrorAtCaller]
    public bool AppendFormatted<T>(T value, int alignment)
    {
        Values.Append(ref _sink, value, alignment, ""u8);
        return _sink.Succeeding();
    }

    [CompileErrorAtCaller]
    public bool AppendFormatted<T>(T value, int alignment, [Comptime] ReadOnlySpan<byte> format)
    {
        Values.Append(ref _sink, value, alignment, format);
        return _sink.Succeeding();
    }

    public Result Finish() => _sink.Finish();

    internal Result FinishLine()
    {
        _sink.Append("\n"u8);
        return _sink.Finish();
    }
}
