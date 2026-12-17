using System.Runtime.CompilerServices;
using System.Text;

namespace Std;

internal static unsafe class Values
{
    private const int DecimalBase = 10;
    private const int HexadecimalBase = 16;
    private const int BinaryBase = 2;
    private const int WidestInteger = 64;
    private const int WideBytes = 16;
    private const int WidestDigits = 128;
    private const int BitsPerByte = 8;
    private const int NibblesPerByte = 2;
    private const int FormatMethod = 0;
    private const int ValidationMethod = 1;
    private const int OptionalValue = 0;
    private const int OptionalPresence = 1;
    private const int UnionTag = 0;
    private const int LongestRune = 4;
    private const int DoubleMantissa = 52;
    private const int DoubleExponent = 11;
    private const int DoublePositional = 15;
    private const int SingleMantissa = 23;
    private const int SingleExponent = 8;
    private const int SinglePositional = 7;
    private const int HalfMantissa = 10;
    private const int HalfExponent = 5;
    private const int HalfPositional = 5;

    private delegate Result Formatter(void* self, IWriter writer, ReadOnlySpan<byte> format);

    private delegate bool Validator(ReadOnlySpan<byte> format);

    /// <summary>Formats <c>value</c> into <c>sink</c> with <c>alignment</c> and <c>format</c>; the interpolated string handlers call it.</summary>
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
        else if (type == TypeInfo.Of<System.Text.Rune>())
        {
            _ = Comptime(() => Specifier.Absent(format));
            WriteRune(ref sink, *(int*)value);
        }
        else if (type.Kind == TypeKind.Optional)
        {
            _ = Comptime(() => Specifier.Absent(format));
            WriteOptional(type, ref sink, value);
        }
        else if (type.Kind == TypeKind.Union)
        {
            _ = Comptime(() => Specifier.Absent(format));
            WriteUnion(type, ref sink, value);
        }
        else if (type.Kind == TypeKind.Array)
        {
            _ = Comptime(() => Specifier.Absent(format));
            WriteSequence(type.Element(), ref sink, value, type.Length);
        }
        else if (type.Kind == TypeKind.Int && Comptime(() => type.Size == WideBytes))
        {
            WriteWide(ref sink, *(UInt128*)value, type.Signed, Comptime(() => Specifier.ForInteger(format)));
        }
        else if (type.Kind == TypeKind.Int)
        {
            WriteInteger(ref sink, value, type.Size, type.Signed, Comptime(() => Specifier.ForInteger(format)));
        }
        else if (type.Kind == TypeKind.Float)
        {
            WriteFloat(ref sink, value, type.Size, Comptime(() => Specifier.ForFloat(format)));
        }
        else if (type.Kind == TypeKind.Enum)
        {
            bool numeric = Comptime(() => Specifier.ForEnum(format));
            if (type.Flags)
            {
                WriteFlags(type, ref sink, value, numeric);
            }
            else
            {
                WriteEnum(type, ref sink, value, numeric);
            }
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
            ReadOnlySpan<byte> raw = *(ReadOnlySpan<byte>*)value;
            fixed (byte* first = raw)
            {
                WriteSequence(type.Element(), ref sink, first, raw.Length);
            }
        }
        else if (type.Kind == TypeKind.Struct)
        {
            _ = Comptime(() => Specifier.Absent(format));
            if (Comptime(() => Mem.Eql<byte>(type.Name, "tuple"u8)))
            {
                WriteTuple(type, ref sink, value);
            }
            else
            {
                WriteStruct(type, ref sink, value);
            }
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

    private static void WriteWide(ref _FmtSink sink, UInt128 bits, bool signed, [Comptime] Specifier specifier)
    {
        bool upper = specifier.Letter == (byte)'X';
        int radix = upper || specifier.Letter == (byte)'x' ? HexadecimalBase : specifier.Letter == (byte)'B' ? BinaryBase : DecimalBase;
        if (radix == DecimalBase && signed && (bits >> (WidestDigits - 1)) != 0)
        {
            sink.Append("-"u8);
            bits = unchecked((UInt128)0 - bits);
        }

        byte* digits = stackalloc byte[WidestDigits];
        int start = WidestDigits;
        do
        {
            int digit = (int)(bits % (UInt128)(ulong)radix);
            start--;
            digits[start] = (byte)(digit < DecimalBase ? '0' + digit : (upper ? 'A' : 'a') + digit - DecimalBase);
            bits /= (UInt128)(ulong)radix;
        }
        while (bits != 0);

        sink.Repeat((byte)'0', specifier.Precision - (WidestDigits - start));
        sink.Append(new ReadOnlySpan<byte>(digits + start, WidestDigits - start));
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
    private static void WriteEnum([Comptime] TypeInfo type, ref _FmtSink sink, byte* value, bool numeric)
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

    private static void WriteFloat(ref _FmtSink sink, byte* value, int size, [Comptime] Specifier specifier)
    {
        ulong bits = Read(value, size);
        bool precise = specifier.Precise;
        if (size == sizeof(double))
        {
            FloatText.Write(ref sink, bits, DoubleMantissa, DoubleExponent, DoublePositional, specifier.Letter, specifier.Precision, precise);
        }
        else if (size == sizeof(float))
        {
            FloatText.Write(ref sink, bits, SingleMantissa, SingleExponent, SinglePositional, specifier.Letter, specifier.Precision, precise);
        }
        else
        {
            FloatText.Write(ref sink, bits, HalfMantissa, HalfExponent, HalfPositional, specifier.Letter, specifier.Precision, precise);
        }
    }

    [CompileErrorAtCaller]
    private static void WriteSequence([Comptime] TypeInfo element, ref _FmtSink sink, byte* first, int length)
    {
        sink.Append("["u8);
        for (int i = 0; i < length; i++)
        {
            if (i > 0)
            {
                sink.Append(", "u8);
            }

            Write(element, ref sink, first + (nint)i * element.Size, ""u8);
        }

        sink.Append("]"u8);
    }

    [CompileErrorAtCaller]
    private static void WriteOptional([Comptime] TypeInfo type, ref _FmtSink sink, byte* value)
    {
        if (*(bool*)(value + Comptime(() => type.Fields[OptionalPresence].Offset)))
        {
            Write(type.Element(), ref sink, value + Comptime(() => type.Fields[OptionalValue].Offset), ""u8);
        }
    }

    [CompileErrorAtCaller]
    private static void WriteUnion([Comptime] TypeInfo type, ref _FmtSink sink, byte* value)
    {
        ulong tag = Read(value, Comptime(() => type.Fields[UnionTag].Type.Size));
        ulong member = 0;
        bool beforeMembers = true;
        foreach (var field in type.Fields)
        {
            if (!beforeMembers)
            {
                if (member == tag)
                {
                    Write(field.Type, ref sink, value + field.Offset, ""u8);
                }

                member++;
            }

            beforeMembers = false;
        }
    }

    [CompileErrorAtCaller]
    private static void WriteTuple([Comptime] TypeInfo type, ref _FmtSink sink, byte* value)
    {
        sink.Append("("u8);
        bool first = true;
        foreach (var field in type.Fields)
        {
            if (!first)
            {
                sink.Append(", "u8);
            }

            Write(field.Type, ref sink, value + field.Offset, ""u8);
            first = false;
        }

        sink.Append(")"u8);
    }

    [CompileErrorAtCaller]
    private static void WriteFlags([Comptime] TypeInfo type, ref _FmtSink sink, byte* value, bool numeric)
    {
        ulong bits = Read(value, type.Size);
        ulong covered = 0;
        bool zeroNamed = false;
        foreach (var member in type.Members)
        {
            ulong flag = Truncated(member.Value, type.Size);
            if ((bits & flag) == flag)
            {
                covered |= flag;
                zeroNamed |= flag == 0;
            }
        }

        if (numeric || covered != bits || (bits == 0 && !zeroNamed))
        {
            WriteDecimal(ref sink, bits, type.Size, type.Signed, 0);
            return;
        }

        bool first = true;
        foreach (var member in type.Members)
        {
            ulong flag = Truncated(member.Value, type.Size);
            if ((bits & flag) == flag && (flag != 0 || bits == 0))
            {
                if (!first)
                {
                    sink.Append(", "u8);
                }

                sink.Append(member.Name);
                first = false;
            }
        }
    }

    private static void WriteRune(ref _FmtSink sink, int scalar)
    {
        byte* encoded = stackalloc byte[LongestRune];
        int length = Utf8.Encode(scalar, encoded);
        sink.Append(new ReadOnlySpan<byte>(encoded, length));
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

internal enum Color
{
    Red,
    Green,
    Blue,
}

[Flags]
internal enum Permission
{
    None = 0,
    Read = 1,
    Write = 2,
    Execute = 4,
}

internal struct Point
{
    public int X;
    public int Y;
    internal int _hidden;
}

internal struct Empty
{
}

internal struct Shouting : IFormattable
{
    public int Value;

    public Result Format(IWriter writer, ReadOnlySpan<byte> format)
    {
        Fmt.Write(writer, $"<{Value}").Try();
        writer.Write(format).Try();
        return writer.Write(">"u8);
    }

    public static bool IsValidFormat(ReadOnlySpan<byte> format) => format.Length <= 1;
}

[Union]
internal interface IMark
{
    int Weight();
}

internal struct Heavy : IMark
{
    public int Size;

    public int Weight() => 2;
}

internal unsafe struct Handle
{
    public int* Target;
}

static unsafe class ValuesTests
{
    private const int Room = 512;

    [Test]
    static Result IntegersWriteDecimalByDefault()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        Assert.Equal("0", Assert.Ok(string.Format(buffer, $"{0}")).Try()).Try();
        Assert.Equal("-42", Assert.Ok(string.Format(buffer, $"{-42}")).Try()).Try();
        Assert.Equal("2147483647", Assert.Ok(string.Format(buffer, $"{int.MaxValue}")).Try()).Try();
        Assert.Equal("-2147483648", Assert.Ok(string.Format(buffer, $"{int.MinValue}")).Try()).Try();
        Assert.Equal("-128", Assert.Ok(string.Format(buffer, $"{(sbyte)-128}")).Try()).Try();
        Assert.Equal("255", Assert.Ok(string.Format(buffer, $"{(byte)255}")).Try()).Try();
        Assert.Equal("65535", Assert.Ok(string.Format(buffer, $"{(ushort)65535}")).Try()).Try();
        Assert.Equal("-32768", Assert.Ok(string.Format(buffer, $"{short.MinValue}")).Try()).Try();
        Assert.Equal("18446744073709551615", Assert.Ok(string.Format(buffer, $"{ulong.MaxValue}")).Try()).Try();
        Assert.Equal("-9223372036854775808", Assert.Ok(string.Format(buffer, $"{long.MinValue}")).Try()).Try();
        Assert.Equal("170141183460469231731687303715884105727", Assert.Ok(string.Format(buffer, $"{Int128.MaxValue}")).Try()).Try();
        Assert.Equal("-170141183460469231731687303715884105728", Assert.Ok(string.Format(buffer, $"{Int128.MinValue}")).Try()).Try();
        Assert.Equal("340282366920938463463374607431768211455", Assert.Ok(string.Format(buffer, $"{UInt128.MaxValue}")).Try()).Try();
        nint native = -7;
        nuint unsignedNative = 9;
        Assert.Equal("-7", Assert.Ok(string.Format(buffer, $"{native}")).Try()).Try();
        return Assert.Equal("9", Assert.Ok(string.Format(buffer, $"{unsignedNative}")).Try());
    }

    [Test]
    static Result IntegerSpecifiers()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        int value = 255;
        Assert.Equal("255", Assert.Ok(string.Format(buffer, $"{value:D}")).Try()).Try();
        Assert.Equal("00255", Assert.Ok(string.Format(buffer, $"{value:D5}")).Try()).Try();
        Assert.Equal("-00007", Assert.Ok(string.Format(buffer, $"{-7:D5}")).Try()).Try();
        Assert.Equal("FF", Assert.Ok(string.Format(buffer, $"{value:X}")).Try()).Try();
        Assert.Equal("ff", Assert.Ok(string.Format(buffer, $"{value:x}")).Try()).Try();
        Assert.Equal("00FF", Assert.Ok(string.Format(buffer, $"{value:X4}")).Try()).Try();
        Assert.Equal("00ff", Assert.Ok(string.Format(buffer, $"{value:x4}")).Try()).Try();
        Assert.Equal("11111111", Assert.Ok(string.Format(buffer, $"{value:B}")).Try()).Try();
        Assert.Equal("0000101", Assert.Ok(string.Format(buffer, $"{5:B7}")).Try()).Try();
        Assert.Equal("FFFFFFFF", Assert.Ok(string.Format(buffer, $"{-1:X}")).Try()).Try();
        Assert.Equal("FF", Assert.Ok(string.Format(buffer, $"{(sbyte)-1:X}")).Try()).Try();
        Assert.Equal("0", Assert.Ok(string.Format(buffer, $"{0:X}")).Try()).Try();
        return Assert.Equal("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF", Assert.Ok(string.Format(buffer, $"{UInt128.MaxValue:X}")).Try());
    }

    [Test]
    static Result BooleansStringsAndRunesWriteTheirText()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        Assert.Equal("True False", Assert.Ok(string.Format(buffer, $"{true} {false}")).Try()).Try();
        Assert.Equal("text", Assert.Ok(string.Format(buffer, $"{"text"}")).Try()).Try();
        ReadOnlySpan<byte> bytes = "raw"u8;
        Assert.Equal("raw", Assert.Ok(string.Format(buffer, $"{bytes}")).Try()).Try();
        foreach (Rune rune in "é".EnumerateRunes())
        {
            Assert.Equal("é", Assert.Ok(string.Format(buffer, $"{rune}")).Try()).Try();
        }

        return Assert.Equal("", Assert.Ok(string.Format(buffer, $"")).Try());
    }

    [Test]
    static Result EnumsWriteMemberNamesOrNumbers()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        Assert.Equal("Green", Assert.Ok(string.Format(buffer, $"{Color.Green}")).Try()).Try();
        Assert.Equal("1", Assert.Ok(string.Format(buffer, $"{Color.Green:D}")).Try()).Try();
        Assert.Equal("7", Assert.Ok(string.Format(buffer, $"{(Color)7}")).Try()).Try();
        Assert.Equal("Read, Execute", Assert.Ok(string.Format(buffer, $"{Permission.Read | Permission.Execute}")).Try()).Try();
        Assert.Equal("None", Assert.Ok(string.Format(buffer, $"{Permission.None}")).Try()).Try();
        Assert.Equal("9", Assert.Ok(string.Format(buffer, $"{(Permission)9}")).Try()).Try();
        return Assert.Equal("3", Assert.Ok(string.Format(buffer, $"{Permission.Read | Permission.Write:D}")).Try());
    }

    [Test]
    static Result StructsTuplesOptionalsAndSequences()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        var point = new Point { X = 1, Y = -2, _hidden = 9 };
        Assert.Equal("Point { X = 1, Y = -2 }", Assert.Ok(string.Format(buffer, $"{point}")).Try()).Try();
        Assert.Equal("Empty { }", Assert.Ok(string.Format(buffer, $"{new Empty()}")).Try()).Try();
        Assert.Equal("(1, True)", Assert.Ok(string.Format(buffer, $"{(1, true)}")).Try()).Try();
        int? present = 5;
        int? absent = null;
        Assert.Equal("5", Assert.Ok(string.Format(buffer, $"{present}")).Try()).Try();
        Assert.Equal("", Assert.Ok(string.Format(buffer, $"{absent}")).Try()).Try();
        int* items = stackalloc int[] { 1, 2, 3 };
        var span = new Span<int>(items, 3);
        Assert.Equal("[1, 2, 3]", Assert.Ok(string.Format(buffer, $"{span}")).Try()).Try();
        Assert.Equal("[]", Assert.Ok(string.Format(buffer, $"{default(Span<int>)}")).Try()).Try();
        IMark mark = new Heavy { Size = 3 };
        return Assert.Equal("Heavy { Size = 3 }", Assert.Ok(string.Format(buffer, $"{mark}")).Try());
    }

    [Test]
    static Result PointersWriteTheirAddressInHexadecimal()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        var handle = new Handle { Target = null };
        string text = Assert.Ok(string.Format(buffer, $"{handle}")).Try();
        Assert.True(text.StartsWith("Handle { Target = 0x")).Try();
        Assert.True(text.EndsWith("0 }")).Try();
        ReadOnlySpan<byte> bytes = text;
        return Assert.Equal(20 + sizeof(nuint) * 2 + 2, bytes.Length);
    }

    [Test]
    static Result FormattersWriteThemselvesWithTheHoleSpecifier()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        var value = new Shouting { Value = 5 };
        Assert.Equal("<5>", Assert.Ok(string.Format(buffer, $"{value}")).Try()).Try();
        return Assert.Equal("<5!>", Assert.Ok(string.Format(buffer, $"{value:!}")).Try());
    }

    [Test]
    static Result AlignmentPadsWithSpaces()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        Assert.Equal("[   42]", Assert.Ok(string.Format(buffer, $"[{42,5}]")).Try()).Try();
        Assert.Equal("[42   ]", Assert.Ok(string.Format(buffer, $"[{42,-5}]")).Try()).Try();
        Assert.Equal("[12345]", Assert.Ok(string.Format(buffer, $"[{12345,3}]")).Try()).Try();
        Assert.Equal("[  ff]", Assert.Ok(string.Format(buffer, $"[{255,4:x}]")).Try()).Try();
        Assert.Equal("[  é]", Assert.Ok(string.Format(buffer, $"[{"é",3}]")).Try()).Try();
        Assert.Equal("[é  ]", Assert.Ok(string.Format(buffer, $"[{"é",-3}]")).Try()).Try();
        var value = new Shouting { Value = 5 };
        Assert.Equal("[  <5>]", Assert.Ok(string.Format(buffer, $"[{value,5}]")).Try()).Try();
        return Assert.Equal("[<5>  ]", Assert.Ok(string.Format(buffer, $"[{value,-5}]")).Try());
    }
}
