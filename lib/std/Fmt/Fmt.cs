using System.Runtime.CompilerServices;

namespace Std;

public static class Fmt
{
    public static Result Write(IWriter writer, [InterpolatedStringHandlerArgument("writer")] ref WriterHandler handler) => handler.Finish();

    extension(string)
    {
        public static Result<string> Format(Span<byte> buffer, [InterpolatedStringHandlerArgument("buffer")] ref BufferHandler handler) => handler.Text();

        public static Result<string> Format(IAllocator allocator, [InterpolatedStringHandlerArgument("allocator")] ref AllocatorHandler handler) => handler.Text();
    }
}
