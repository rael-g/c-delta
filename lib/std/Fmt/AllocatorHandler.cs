using System.Runtime.CompilerServices;

namespace Std;

[InterpolatedStringHandler]
public struct AllocatorHandler
{
    public _FmtSink _sink;

    public AllocatorHandler(int literalLength, int formattedCount, IAllocator allocator)
    {
        _sink = _FmtSink.ToAllocator(allocator, literalLength, formattedCount);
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

    internal Result<string> Text() => _sink.AllocatedText();
}
