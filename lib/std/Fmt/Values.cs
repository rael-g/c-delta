using System.Runtime.CompilerServices;

namespace Std;

internal static unsafe class Values
{
    private const int DecimalBase = 10;
    private const int HexadecimalBase = 16;
    private const int BinaryBase = 2;
    private const int WidestInteger = 64;
    private const int BitsPerByte = 8;
    private const int NibblesPerByte = 2;
    private const int FormatMethod = 0;
    private const int ValidationMethod = 1;

    private delegate Result Formatter(void* self, IWriter writer, ReadOnlySpan<byte> format);

    private delegate bool Validator(ReadOnlySpan<byte> format);

    [CompileErrorAtCaller]
    public static void Append<T>(ref _FmtSink sink, T value, int alignment, [Comptime] ReadOnlySpan<byte> format)
    {
        fixed (byte* start = &Unsafe.As<T, byte>(ref value))
        {
            if (alignment == 0)
            {
                Write(TypeInfo.Of<T>(), ref sink, start, format);
                return;
            }

            _FmtSink counter = _FmtSink.Counter();
            Write(TypeInfo.Of<T>(), ref counter, start, format);
            int width = Comptime(() => TypeInfo.Of<T>().Implements(typeof(IFormattable))) ? counter.ByteCount : counter.CharacterCount;
            int wanted = alignment < 0 ? -alignment : alignment;
            if (alignment > 0)
            {
                sink.Repeat((byte)' ', wanted - width);
            }

            Write(TypeInfo.Of<T>(), ref sink, start, format);
            if (alignment < 0)
            {
                sink.Repeat((byte)' ', wanted - width);
            }
        }
    }

    [CompileErrorAtCaller]
    private static void Write([Comptime] TypeInfo type, ref _FmtSink sink, byte* value, [Comptime] ReadOnlySpan<byte> format)
    {
        if (Comptime(() => type.Implements(typeof(IFormattable))))
        {
            WriteFormattable(type, ref sink, value, format);
        }
        else if (type == TypeInfo.Of<bool>())
        {
            _ = Comptime(() => Specifier.Absent(format));
            sink.Append(*value != 0 ? "True"u8 : "False"u8);
        }
        else if (type == TypeInfo.Of<string>() || type == TypeInfo.Of<ReadOnlySpan<byte>>() || type == TypeInfo.Of<Span<byte>>())
        {
            _ = Comptime(() => Specifier.Absent(format));
            sink.Append(*(ReadOnlySpan<byte>*)value);
        }
        else if (type.Kind == TypeKind.Int)
        {
            WriteInteger(ref sink, value, type.Size, type.Signed, Comptime(() => Specifier.ForInteger(format)));
        }
        else if (type.Kind == TypeKind.Enum)
        {
            WriteEnum(type, ref sink, value, Comptime(() => Specifier.ForEnum(format)));
        }
        else if (type.Kind == TypeKind.Pointer)
        {
            _ = Comptime(() => Specifier.Absent(format));
            sink.Append("0x"u8);
            WriteDigits(ref sink, (ulong)*(nuint*)value, HexadecimalBase, false, type.Size * NibblesPerByte);
        }
        else if (type.Kind == TypeKind.Span)
        {
            _ = Comptime(() => Specifier.Absent(format));
            WriteElements(type.Element(), ref sink, (ReadOnlySpan<byte>*)value);
        }
        else if (type.Kind == TypeKind.Struct)
        {
            _ = Comptime(() => Specifier.Absent(format));
            WriteStruct(type, ref sink, value);
        }
        else
        {
            CompileError("a value of this type cannot be formatted"u8);
        }
    }

    [CompileErrorAtCaller]
    private static void WriteFormattable([Comptime] TypeInfo type, ref _FmtSink sink, byte* value, [Comptime] ReadOnlySpan<byte> format)
    {
        _ = Comptime(() => Accepts(type, format));
        Formatter formatter = Comptime(() => type.Implementation(typeof(IFormattable))[FormatMethod].As<Formatter>());
        Result written = formatter(value, Interface<IWriter>.Of(ref sink), format);
        if (written.IsError)
        {
            sink.Reject(written);
        }
    }

    [CompileErrorAtCaller]
    private static bool Accepts(TypeInfo type, ReadOnlySpan<byte> format)
    {
        Validator validator = type.Implementation(typeof(IFormattable))[ValidationMethod].As<Validator>();
        if (!validator(format))
        {
            Specifier.Refuse();
        }

        return true;
    }

    [CompileErrorAtCaller]
    private static void WriteInteger(ref _FmtSink sink, byte* value, int size, bool signed, [Comptime] Specifier specifier)
    {
        ulong bits = Read(value, size);
        if (specifier.Letter == (byte)'X' || specifier.Letter == (byte)'x')
        {
            WriteDigits(ref sink, bits, HexadecimalBase, specifier.Letter == (byte)'X', specifier.Precision);
        }
        else if (specifier.Letter == (byte)'B')
        {
            WriteDigits(ref sink, bits, BinaryBase, false, specifier.Precision);
        }
        else
        {
            WriteDecimal(ref sink, bits, size, signed, specifier.Precision);
        }
    }

    private static void WriteDecimal(ref _FmtSink sink, ulong bits, int size, bool signed, int precision)
    {
        int unused = WidestInteger - size * BitsPerByte;
        if (signed && (bits >> (size * BitsPerByte - 1)) != 0)
        {
            sink.Append("-"u8);
            long extended = unchecked((long)(bits << unused)) >> unused;
            bits = unchecked(0UL - (ulong)extended);
        }

        WriteDigits(ref sink, bits, DecimalBase, false, precision);
    }

    private static void WriteDigits(ref _FmtSink sink, ulong number, int radix, bool upper, int precision)
    {
        byte* digits = stackalloc byte[WidestInteger];
        int start = WidestInteger;
        do
        {
            int digit = (int)(number % (ulong)radix);
            start--;
            digits[start] = (byte)(digit < DecimalBase ? '0' + digit : (upper ? 'A' : 'a') + digit - DecimalBase);
            number /= (ulong)radix;
        }
        while (number != 0);

        sink.Repeat((byte)'0', precision - (WidestInteger - start));
        sink.Append(new ReadOnlySpan<byte>(digits + start, WidestInteger - start));
    }

    private static ulong Read(byte* value, int size)
    {
        if (size == sizeof(byte)) return *value;
        if (size == sizeof(ushort)) return *(ushort*)value;
        if (size == sizeof(uint)) return *(uint*)value;
        return *(ulong*)value;
    }

    [CompileErrorAtCaller]
    private static void WriteEnum([Comptime] TypeInfo type, ref _FmtSink sink, byte* value, [Comptime] bool numeric)
    {
        ulong bits = Read(value, type.Size);
        bool named = false;
        if (!numeric)
        {
            foreach (var member in type.Members)
            {
                if (!named && bits == Truncated(member.Value, type.Size))
                {
                    sink.Append(member.Name);
                    named = true;
                }
            }
        }

        if (!named)
        {
            WriteDecimal(ref sink, bits, type.Size, type.Signed, 0);
        }
    }

    private static ulong Truncated(long value, int size) => unchecked((ulong)value) & (ulong.MaxValue >> (WidestInteger - size * BitsPerByte));

    [CompileErrorAtCaller]
    private static void WriteElements([Comptime] TypeInfo element, ref _FmtSink sink, ReadOnlySpan<byte>* span)
    {
        ReadOnlySpan<byte> raw = *span;
        fixed (byte* first = raw)
        {
            sink.Append("["u8);
            for (int i = 0; i < raw.Length; i++)
            {
                if (i > 0)
                {
                    sink.Append(", "u8);
                }

                Write(element, ref sink, first + (nint)i * element.Size, ""u8);
            }

            sink.Append("]"u8);
        }
    }

    [CompileErrorAtCaller]
    private static void WriteStruct([Comptime] TypeInfo type, ref _FmtSink sink, byte* value)
    {
        sink.Append(type.Name);
        sink.Append(" {"u8);
        bool first = true;
        foreach (var field in type.Fields)
        {
            if (field.Name[0] != (byte)'_')
            {
                sink.Append(first ? " "u8 : ", "u8);
                sink.Append(field.Name);
                sink.Append(" = "u8);
                Write(field.Type, ref sink, value + field.Offset, ""u8);
                first = false;
            }
        }

        sink.Append(" }"u8);
    }
}
