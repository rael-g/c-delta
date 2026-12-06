using System.Runtime.CompilerServices;

namespace Std;

/// <summary>Formatting into writers, buffers and allocations.</summary>
public static class Fmt
{
    /// <summary>Formats the interpolated string into <c>writer</c> and returns the first error.</summary>
    public static Result Write(IWriter writer, [InterpolatedStringHandlerArgument("writer")] ref WriterHandler handler) => handler.Finish();

    extension(string)
    {
        /// <summary>Formats the interpolated string at the start of <c>buffer</c> and returns the text, or <c>NoSpaceLeft</c> when it does not fit.</summary>
        public static Result<string> Format(Span<byte> buffer, [InterpolatedStringHandlerArgument("buffer")] ref BufferHandler handler) => handler.Text();

        /// <summary>Formats the interpolated string into memory from <c>allocator</c> and returns exactly that allocation as text, or <c>OutOfMemory</c>.</summary>
        public static Result<string> Format(IAllocator allocator, [InterpolatedStringHandlerArgument("allocator")] ref AllocatorHandler handler) => handler.Text();
    }
}
