namespace Std;

public static partial class Text
{
    /// <summary>Returns the bytes as text over the same memory, or <c>InvalidUtf8</c>.</summary>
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
        /// <summary>Returns whether the text begins with <c>prefix</c>.</summary>
        public bool StartsWith(string prefix)
        {
            ReadOnlySpan<byte> bytes = value;
            return bytes.StartsWith((ReadOnlySpan<byte>)prefix);
        }

        /// <summary>Returns whether the text ends with <c>suffix</c>.</summary>
        public bool EndsWith(string suffix)
        {
            ReadOnlySpan<byte> bytes = value;
            return bytes.EndsWith((ReadOnlySpan<byte>)suffix);
        }

        /// <summary>Returns whether <c>part</c> occurs in the text.</summary>
        public bool Contains(string part)
        {
            ReadOnlySpan<byte> bytes = value;
            return bytes.IndexOf((ReadOnlySpan<byte>)part) >= 0;
        }

        /// <summary>Returns the parts of the text between occurrences of <c>separator</c>, as views, in order; an empty separator gives the whole text.</summary>
        public StringSplitEnumerator Split(string separator, StringSplitOptions options = StringSplitOptions.None)
        {
            if ((options & ~(StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) != 0)
            {
                Defect.Illegal("split options are not members of StringSplitOptions"u8);
            }

            return new StringSplitEnumerator { _remaining = value, _separator = separator, _current = "", _options = options };
        }

        /// <summary>Returns whether the texts are equal rune by rune after the simple uppercase mapping.</summary>
        public bool EqualsIgnoreCase(string other) => CaseMapping.EqualsUpper(value, other);

        /// <summary>Returns the text with the simple uppercase mappings applied, in memory from <c>allocator</c>.</summary>
        public Result<string, AllocError> ToUpper(IAllocator allocator) => CaseMapping.Map(allocator, value, CaseTables.Mappings.Upper);

        /// <summary>Returns the text with the simple lowercase mappings applied, in memory from <c>allocator</c>.</summary>
        public Result<string, AllocError> ToLower(IAllocator allocator) => CaseMapping.Map(allocator, value, CaseTables.Mappings.Lower);

        /// <summary>Returns the text without its leading white space, as a view.</summary>
        public string TrimStart()
        {
            ReadOnlySpan<byte> bytes = value;
            return Utf8.Trusted(bytes.Slice(Whitespace.LeadingLength(bytes)));
        }

        /// <summary>Returns the text without its trailing white space, as a view.</summary>
        public string TrimEnd()
        {
            ReadOnlySpan<byte> bytes = value;
            return Utf8.Trusted(bytes.Slice(0, Whitespace.LengthWithoutTrailing(bytes)));
        }

        /// <summary>Returns the text without its leading and trailing white space, as a view.</summary>
        public string Trim() => value.TrimStart().TrimEnd();

        /// <summary>Splits at the first occurrence of <c>separator</c> into views on both sides, or returns null when it does not occur.</summary>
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
        /// <summary>Joins <c>values</c> into memory from <c>allocator</c>.</summary>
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
