namespace Std;

public static partial class Text
{
    public static Result<string, TextError> FromUtf8(ReadOnlySpan<byte> bytes)
    {
        if (!Utf8.IsValid(bytes))
        {
            return TextError.InvalidUtf8;
        }

        return Utf8.Trusted(bytes);
    }

    extension(string value)
    {
        public bool StartsWith(string prefix)
        {
            ReadOnlySpan<byte> bytes = value;
            return bytes.StartsWith((ReadOnlySpan<byte>)prefix);
        }

        public bool EndsWith(string suffix)
        {
            ReadOnlySpan<byte> bytes = value;
            return bytes.EndsWith((ReadOnlySpan<byte>)suffix);
        }

        public bool Contains(string part)
        {
            ReadOnlySpan<byte> bytes = value;
            return bytes.IndexOf((ReadOnlySpan<byte>)part) >= 0;
        }

        public StringSplitEnumerator Split(string separator, StringSplitOptions options = StringSplitOptions.None)
        {
            if ((options & ~(StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) != 0)
            {
                Defect.Illegal("split options are not members of StringSplitOptions"u8);
            }

            return new StringSplitEnumerator { _remaining = value, _separator = separator, _current = "", _options = options };
        }

        public bool EqualsIgnoreCase(string other) => CaseMapping.EqualsUpper(value, other);

        public Result<string, AllocError> ToUpper(IAllocator allocator) => CaseMapping.Map(allocator, value, CaseTables.Mappings.Upper);

        public Result<string, AllocError> ToLower(IAllocator allocator) => CaseMapping.Map(allocator, value, CaseTables.Mappings.Lower);

        public string TrimStart()
        {
            ReadOnlySpan<byte> bytes = value;
            return Utf8.Trusted(bytes.Slice(Whitespace.LeadingLength(bytes)));
        }

        public string TrimEnd()
        {
            ReadOnlySpan<byte> bytes = value;
            return Utf8.Trusted(bytes.Slice(0, Whitespace.LengthWithoutTrailing(bytes)));
        }

        public string Trim() => value.TrimStart().TrimEnd();

        public (string Before, string After)? SplitOnce(string separator)
        {
            ReadOnlySpan<byte> bytes = value;
            ReadOnlySpan<byte> wanted = separator;
            int at = bytes.IndexOf(wanted);
            if (at < 0)
            {
                return null;
            }

            return (Utf8.Trusted(bytes.Slice(0, at)), Utf8.Trusted(bytes.Slice(at + wanted.Length)));
        }
    }

    extension(string)
    {
        public static Result<string, AllocError> Concat(IAllocator allocator, params ReadOnlySpan<string> values)
        {
            int length = 0;
            foreach (string part in values)
            {
                ReadOnlySpan<byte> bytes = part;
                length = checked(length + bytes.Length);
            }

            if (!Mem.AllocSpan<byte>(allocator, length).TryGet(out Span<byte> text, out AllocError error))
            {
                return error;
            }

            int at = 0;
            foreach (string part in values)
            {
                ReadOnlySpan<byte> bytes = part;
                Mem.Copy(bytes, text.Slice(at, bytes.Length));
                at += bytes.Length;
            }

            return Utf8.Trusted(text);
        }
    }
}
