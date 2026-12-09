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

        /// <summary>Writes the parts of the text between occurrences of <c>separator</c> as views into <c>parts</c> and returns how many it wrote; when there are more parts than room, the last one holds the rest of the text unsplit.</summary>
        public int Split(string separator, Span<string> parts, StringSplitOptions options = StringSplitOptions.None)
        {
            if ((options & ~(StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) != 0)
            {
                Defect.Illegal("split options are not members of StringSplitOptions"u8);
            }

            ReadOnlySpan<byte> rest = value;
            ReadOnlySpan<byte> wanted = separator;
            int written = 0;
            while (written < parts.Length)
            {
                int at = wanted.Length == 0 ? -1 : rest.IndexOf(wanted);
                bool final = at < 0 || written == parts.Length - 1;
                string part = Utf8.Trusted(final ? rest : rest.Slice(0, at));
                if ((options & StringSplitOptions.TrimEntries) != 0)
                {
                    part = part.Trim();
                }

                ReadOnlySpan<byte> bytes = part;
                if (bytes.Length > 0 || (options & StringSplitOptions.RemoveEmptyEntries) == 0)
                {
                    parts[written] = part;
                    written++;
                }

                if (final)
                {
                    break;
                }

                rest = rest.Slice(at + wanted.Length);
            }

            return written;
        }

        /// <summary>Returns the lines of the text as views without their endings, which are <c>\n</c>, <c>\r\n</c> or <c>\r</c>; a final ending starts no empty line.</summary>
        public StringLineEnumerator EnumerateLines() => new StringLineEnumerator { _remaining = value, _current = "" };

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

static unsafe class TextTests
{
    private const int Room = 4096;

    [Test]
    static Result FromUtf8ViewsValidBytes()
    {
        ReadOnlySpan<byte> bytes = "h\u00e9llo \u4e16\u754c"u8;
        string text = Assert.Ok(Text.FromUtf8(bytes)).Try();
        return Assert.True(text.StartsWith("h\u00e9"));
    }

    [Test]
    static Result FromUtf8RejectsInvalidBytes()
    {
        byte* bad = stackalloc byte[] { 0x61, 0xFF, 0x62 };
        return Assert.Error(TextError.InvalidUtf8, Text.FromUtf8(new ReadOnlySpan<byte>(bad, 3)));
    }

    [Test]
    static Result StartsEndsWithAndContains()
    {
        Assert.True("hello".StartsWith("he")).Try();
        Assert.False("hello".StartsWith("lo")).Try();
        Assert.True("hello".EndsWith("lo")).Try();
        Assert.False("hello".EndsWith("he")).Try();
        Assert.True("hello".Contains("ell")).Try();
        Assert.False("hello".Contains("elf")).Try();
        Assert.True("hello".StartsWith("")).Try();
        Assert.True("hello".Contains("")).Try();
        return Assert.False("he".StartsWith("hello"));
    }

    [Test]
    static Result SplitOnceSplitsAtTheFirstSeparator()
    {
        var parts = Assert.NotNull("key=a=b".SplitOnce("=")).Try();
        Assert.Equal("key", parts.Before).Try();
        Assert.Equal("a=b", parts.After).Try();
        var edge = Assert.NotNull("=x".SplitOnce("=")).Try();
        Assert.Equal("", edge.Before).Try();
        Assert.Equal("x", edge.After).Try();
        return Assert.Null("none".SplitOnce("="));
    }

    [Test]
    static Result SplitGivesThePartsInOrder()
    {
        int count = 0;
        foreach (string part in "a,b,,c".Split(","))
        {
            Assert.Equal(count == 0 ? "a" : count == 1 ? "b" : count == 2 ? "" : "c", part).Try();
            count++;
        }

        return Assert.Equal(4, count);
    }

    [Test]
    static Result SplitIntoSpanWritesViewsAndCounts()
    {
        string* storage = stackalloc string[4];
        var parts = new Span<string>(storage, 4);
        Assert.Equal(3, "a,b,c".Split(",", parts)).Try();
        Assert.Equal("a", parts[0]).Try();
        Assert.Equal("b", parts[1]).Try();
        Assert.Equal("c", parts[2]).Try();
        Assert.Equal(2, "k=v".Split("=", parts)).Try();
        Assert.Equal(1, "none".Split(",", parts)).Try();
        Assert.Equal("none", parts[0]).Try();
        Assert.Equal(1, "abc".Split("", parts)).Try();
        return Assert.Equal(2, ",".Split(",", parts));
    }

    [Test]
    static Result SplitIntoSpanKeepsTheRestInTheLastElement()
    {
        string* storage = stackalloc string[2];
        var parts = new Span<string>(storage, 2);
        Assert.Equal(2, "a,b,c,d".Split(",", parts)).Try();
        Assert.Equal("a", parts[0]).Try();
        Assert.Equal("b,c,d", parts[1]).Try();
        var none = new Span<string>(storage, 0);
        return Assert.Equal(0, "a,b".Split(",", none));
    }

    [Test]
    static Result SplitIntoSpanHonorsTheOptions()
    {
        string* storage = stackalloc string[4];
        var parts = new Span<string>(storage, 4);
        Assert.Equal(2, "a,,b,".Split(",", parts, StringSplitOptions.RemoveEmptyEntries)).Try();
        Assert.Equal("b", parts[1]).Try();
        Assert.Equal(3, " a , b ,c".Split(",", parts, StringSplitOptions.TrimEntries)).Try();
        Assert.Equal("a", parts[0]).Try();
        Assert.Equal("b", parts[1]).Try();
        Assert.Equal(2, " a ,  , b".Split(",", parts, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Try();
        return Assert.Equal("b", parts[1]);
    }

    private static int CountLines(string text)
    {
        int count = 0;
        foreach (string line in text.EnumerateLines())
        {
            count++;
        }

        return count;
    }

    [Test]
    static Result EnumerateLinesSplitsAtEveryKindOfEnding()
    {
        int index = 0;
        foreach (string line in "one\ntwo\r\nthree\rfour".EnumerateLines())
        {
            Assert.Equal(index == 0 ? "one" : index == 1 ? "two" : index == 2 ? "three" : "four", line).Try();
            index++;
        }

        return Assert.Equal(4, index);
    }

    [Test]
    static Result EnumerateLinesKeepsEmptyLinesButNotAfterTheLastEnding()
    {
        Assert.Equal(0, CountLines("")).Try();
        Assert.Equal(1, CountLines("a")).Try();
        Assert.Equal(1, CountLines("a\n")).Try();
        Assert.Equal(2, CountLines("a\n\n")).Try();
        Assert.Equal(2, CountLines("\n\n")).Try();
        Assert.Equal(3, CountLines("a\r\n\r\nb")).Try();
        return Assert.Equal(2, CountLines("a\r\r"));
    }

    [Test]
    static Result EnumerateLinesGivesTheLastLineWithoutATerminator()
    {
        string last = "";
        foreach (string line in "a\nlast".EnumerateLines())
        {
            last = line;
        }

        return Assert.Equal("last", last);
    }

    [Test]
    static Result SplitWithAnEmptySeparatorGivesTheWholeText()
    {
        int count = 0;
        foreach (string part in "abc".Split(""))
        {
            Assert.Equal("abc", part).Try();
            count++;
        }

        return Assert.Equal(1, count);
    }

    [Test]
    static Result SplitWithoutTheSeparatorGivesTheWholeText()
    {
        int count = 0;
        foreach (string part in "abc".Split(";"))
        {
            Assert.Equal("abc", part).Try();
            count++;
        }

        return Assert.Equal(1, count);
    }

    [Test]
    static Result SplitOptionsRemoveEmptyAndTrimEntries()
    {
        int count = 0;
        foreach (string part in " a , , b ,,c".Split(",", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            Assert.Equal(count == 0 ? "a" : count == 1 ? "b" : "c", part).Try();
            count++;
        }

        Assert.Equal(3, count).Try();
        int kept = 0;
        foreach (string part in " a ,,b".Split(",", StringSplitOptions.RemoveEmptyEntries))
        {
            Assert.Equal(kept == 0 ? " a " : "b", part).Try();
            kept++;
        }

        Assert.Equal(2, kept).Try();
        int trimmed = 0;
        foreach (string part in " a ,, b".Split(",", StringSplitOptions.TrimEntries))
        {
            Assert.Equal(trimmed == 0 ? "a" : trimmed == 1 ? "" : "b", part).Try();
            trimmed++;
        }

        return Assert.Equal(3, trimmed);
    }

    [Test]
    static Result SplitOfAnEmptyTextGivesOneEmptyPartUnlessEmptyEntriesAreRemoved()
    {
        int count = 0;
        foreach (string part in "".Split(","))
        {
            Assert.Equal("", part).Try();
            count++;
        }

        Assert.Equal(1, count).Try();
        foreach (string part in "".Split(",", StringSplitOptions.RemoveEmptyEntries))
        {
            return Assert.True(false);
        }

        return default;
    }

    [Test]
    static Result SplitWithAMultiByteSeparator()
    {
        int count = 0;
        foreach (string part in "a\u2192b\u2192c".Split("\u2192"))
        {
            Assert.Equal(count == 0 ? "a" : count == 1 ? "b" : "c", part).Try();
            count++;
        }

        return Assert.Equal(3, count);
    }

    [Test]
    static Result EqualsIgnoreCaseComparesRuneByRune()
    {
        Assert.True("Hello".EqualsIgnoreCase("hELLO")).Try();
        Assert.True("\u00e9cole".EqualsIgnoreCase("\u00c9COLE")).Try();
        Assert.True("\u0431".EqualsIgnoreCase("\u0411")).Try();
        Assert.False("a".EqualsIgnoreCase("ab")).Try();
        Assert.False("ab".EqualsIgnoreCase("a")).Try();
        Assert.False("abc".EqualsIgnoreCase("abd")).Try();
        Assert.False("\u0131".EqualsIgnoreCase("I")).Try();
        Assert.False("\u0130".EqualsIgnoreCase("i")).Try();
        return Assert.True("".EqualsIgnoreCase(""));
    }

    [Test]
    static Result ToUpperAndToLowerApplyTheSimpleMappings()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        Assert.Equal("HELLO \u00c9COLE", Assert.Ok("hello \u00e9cole".ToUpper(allocator)).Try()).Try();
        Assert.Equal("hello \u00e9cole", Assert.Ok("HELLO \u00c9COLE".ToLower(allocator)).Try()).Try();
        Assert.Equal("\u0411\u0412", Assert.Ok("\u0431\u0432".ToUpper(allocator)).Try()).Try();
        Assert.Equal("123 !", Assert.Ok("123 !".ToUpper(allocator)).Try()).Try();
        return Assert.Equal("", Assert.Ok("".ToLower(allocator)).Try());
    }

    [Test]
    static Result CaseMappingLeavesTheDotlessAndDottedIUnchanged()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        Assert.Equal("\u0131", Assert.Ok("\u0131".ToUpper(allocator)).Try()).Try();
        Assert.Equal("\u0130", Assert.Ok("\u0130".ToLower(allocator)).Try()).Try();
        return default;
    }

    [Test]
    static Result CaseMappingAllocatesExactlyTheLengthOfTheResult()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        string upper = Assert.Ok("\u0250".ToUpper(allocator)).Try();
        ReadOnlySpan<byte> bytes = upper;
        Assert.Equal(3, bytes.Length).Try();
        Assert.Equal(1, backing.Live).Try();
        return default;
    }

    [Test]
    static Result CaseMappingReportsOutOfMemory()
    {
        byte* storage = stackalloc byte[1];
        var backing = new TestAllocator(storage, 1);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        Assert.Error(AllocError.OutOfMemory, "abc".ToUpper(allocator)).Try();
        return Assert.Error(AllocError.OutOfMemory, "abc".ToLower(allocator));
    }

    [Test]
    static Result TrimRemovesUnicodeWhiteSpaceFromTheEnds()
    {
        Assert.Equal("a b", " \t\r\na b \n".Trim()).Try();
        Assert.Equal("a ", "\u00a0\u2003a ".TrimStart()).Try();
        Assert.Equal(" a", " a\u3000\u2028".TrimEnd()).Try();
        Assert.Equal("a", "a".Trim()).Try();
        Assert.Equal("", "  \t ".Trim()).Try();
        Assert.Equal("", "".Trim()).Try();
        Assert.Equal("\u00e9", " \u00e9 ".Trim()).Try();
        return Assert.Equal("a\u0085", "a\u0085".TrimStart());
    }

    [Test]
    static Result ConcatJoinsAllValues()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        Assert.Equal("abc", Assert.Ok(string.Concat(allocator, "a", "b", "c")).Try()).Try();
        Assert.Equal("", Assert.Ok(string.Concat(allocator)).Try()).Try();
        return Assert.Equal("x", Assert.Ok(string.Concat(allocator, "x")).Try());
    }

    [Test]
    static Result ConcatReportsOutOfMemory()
    {
        byte* storage = stackalloc byte[1];
        var backing = new TestAllocator(storage, 1);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        return Assert.Error(AllocError.OutOfMemory, string.Concat(allocator, "ab", "cd"));
    }

    [Test(Panics = "split options are not members")]
    static void SplitWithInvalidOptionsPanics()
    {
        _ = "a,b".Split(",", (StringSplitOptions)8);
    }
}
