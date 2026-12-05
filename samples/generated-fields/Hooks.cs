using Std;

ref struct Writer
{
    public Span<byte> Buffer;
    public int Length;

    public Writer(Span<byte> buffer)
    {
        Buffer = buffer;
        Length = 0;
    }

    public ReadOnlySpan<byte> Written() => Buffer.Slice(0, Length);

    public void Append(ReadOnlySpan<byte> text)
    {
        for (int i = 0; i < text.Length; i++) Buffer[Length++] = text[i];
    }
}

static unsafe class Hooks
{
    private const int SourceCapacity = 1024;

    [CompilationHook]
    static void Generate(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics)
    {
        foreach (var type in compilation.Types)
        {
            if (!IsFromInput(type)) continue;

            byte* storage = stackalloc byte[SourceCapacity];
            var buffer = new Span<byte>(storage, SourceCapacity);
            var writer = new Writer(buffer);
            writer.Append("partial struct "u8);
            writer.Append(type.Name);
            writer.Append("\n{\n"u8);
            int count = 0;
            ReadOnlySpan<byte> text = compilation.Inputs[0].Contents;
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != (byte)'\n') continue;

                writer.Append("    public int "u8);
                writer.Append(text.Slice(start, i - start));
                writer.Append(";\n"u8);
                start = i + 1;
                count++;
            }

            writer.Append("    public const int FieldCount = "u8);
            Span<byte> digit = [(byte)('0' + count)];
            writer.Append(digit);
            writer.Append(";\n}\n"u8);
            sources.Add(type.Name, writer.Written());
        }
    }

    [CompilationHook]
    static void Check(Compilation compilation, DiagnosticOutput diagnostics)
    {
        foreach (var type in compilation.Types)
        {
            if (!IsFromInput(type)) continue;

            foreach (var field in type.Fields)
            {
                if (Mem.Eql(field.Name, "Depth"u8))
                {
                    diagnostics.Report("GF0001"u8, Severity.Warning, field.Location, "a depth needs a unit"u8);
                }
            }
        }
    }

    private static bool IsFromInput(TypeInfo type)
    {
        foreach (var attribute in type.Attributes)
        {
            if (Mem.Eql(attribute.Type.Name, "FromInputAttribute"u8)) return true;
        }

        return false;
    }
}
