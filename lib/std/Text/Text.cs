namespace Std;

public static class Text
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
