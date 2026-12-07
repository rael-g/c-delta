using System.Collections.Generic;
using System.Diagnostics;

namespace Std;

/// <summary>The error a failed assertion returns.</summary>
public enum AssertError
{
    /// <summary>An assertion did not hold; its message was written to standard error.</summary>
    Failed,
}

/// <summary>Assertions for tests; each returns an error when it fails, after writing its message to standard error, and is hidden from stack traces.</summary>
[StackTraceHidden]
public static class Assert
{
    /// <summary>Fails unless <c>condition</c> is true.</summary>
    public static Result True(bool condition) => condition ? default : Report("expected true"u8, ""u8, ""u8, ""u8);

    /// <summary>Fails unless <c>condition</c> is false.</summary>
    public static Result False(bool condition) => condition ? Report("expected false"u8, ""u8, ""u8, ""u8) : default;

    /// <summary>Fails unless <c>expected</c> equals <c>actual</c> by the std's equality.</summary>
    [CompileErrorAtCaller]
    public static Result Equal<T>(T expected, T actual)
    {
        if (EqualityComparer<T>.Default.Equals(expected, actual))
        {
            return default;
        }

        Debug.Print($"assertion failed: expected {expected}, got {actual}\n");
        return Fail(AssertError.Failed);
    }

    /// <summary>Fails when <c>expected</c> equals <c>actual</c> by the std's equality.</summary>
    [CompileErrorAtCaller]
    public static Result NotEqual<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            return default;
        }

        Debug.Print($"assertion failed: expected a value other than {expected}\n");
        return Fail(AssertError.Failed);
    }

    /// <summary>Fails unless <c>value</c> is null.</summary>
    [CompileErrorAtCaller]
    public static Result Null<T>(T? value) where T : struct
    {
        if (value is not { } present)
        {
            return default;
        }

        Debug.Print($"assertion failed: expected null, got {present}\n");
        return Fail(AssertError.Failed);
    }

    /// <summary>Returns the value of <c>value</c>, or fails when it is null.</summary>
    public static Result<T> NotNull<T>(T? value) where T : struct
    {
        if (value is not { } present)
        {
            Write("expected a value, got null"u8, ""u8, ""u8, ""u8);
            return Fail(AssertError.Failed);
        }

        return present;
    }

    /// <summary>Fails unless <c>result</c> is the error <c>expected</c>.</summary>
    public static Result Error(Error expected, Result result) =>
        result.IsError ? SameError(expected.Name, result.Error.Name) : ExpectedError(expected.Name);

    /// <summary>Fails unless <c>result</c> is the error <c>expected</c>.</summary>
    public static Result Error<T>(Error expected, Result<T> result) =>
        result.IsError ? SameError(expected.Name, result.Error.Name) : ExpectedError(expected.Name);

    /// <summary>Fails unless <c>result</c> is the error <c>expected</c>.</summary>
    public static Result Error<T, E>(E expected, Result<T, E> result) where E : struct, Enum
    {
        Error wanted = Fail(expected);
        if (!result.IsError)
        {
            return ExpectedError(wanted.Name);
        }

        Error got = Fail(result.Error);
        return SameError(wanted.Name, got.Name);
    }

    /// <summary>Returns the payload of <c>result</c>, or fails when it is an error.</summary>
    public static Result<T> Ok<T, E>(Result<T, E> result) where E : struct, Enum
    {
        if (result.IsError)
        {
            Error got = Fail(result.Error);
            Write("expected ok, got error "u8, got.Name, ""u8, ""u8);
            return Fail(AssertError.Failed);
        }

        return result.Value;
    }

    /// <summary>Fails when <c>result</c> is an error.</summary>
    public static Result Ok(Result result) =>
        result.IsError ? Report("expected ok, got error "u8, result.Error.Name, ""u8, ""u8) : default;

    /// <summary>Returns the payload of <c>result</c>, or fails when it is an error.</summary>
    public static Result<T> Ok<T>(Result<T> result)
    {
        if (result.IsError)
        {
            Write("expected ok, got error "u8, result.Error.Name, ""u8, ""u8);
            return Fail(AssertError.Failed);
        }

        return result.Value;
    }

    private static Result SameError(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual) =>
        Mem.Eql(expected, actual) ? default : Report("expected error "u8, expected, ", got error "u8, actual);

    private static Result ExpectedError(ReadOnlySpan<byte> expected) =>
        Report("expected error "u8, expected, ", got ok"u8, ""u8);

    private static Result Report(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, ReadOnlySpan<byte> third, ReadOnlySpan<byte> fourth)
    {
        Write(first, second, third, fourth);
        return Fail(AssertError.Failed);
    }

    private static void Write(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, ReadOnlySpan<byte> third, ReadOnlySpan<byte> fourth)
    {
        Debug.Print("assertion failed: "u8);
        Debug.Print(first);
        Debug.Print(second);
        Debug.Print(third);
        Debug.Print(fourth);
        Debug.Print("\n"u8);
    }
}

internal enum Mood
{
    Calm,
    Angry,
}

static class AssertTests
{
    private static Result<int, Mood> Soothed() => 5;

    private static Result<int, Mood> Upset() => Mood.Angry;

    private static Result<int> Plain() => 6;

    private static Result<int> Broken() => Fail(IoError.NotFound);

    private static Result Fine() => default;

    private static Result Wrong() => Fail(IoError.NotFound);

    private static Result Failed(Result outcome) => Assert.Error(Fail(AssertError.Failed), outcome);

    [Test]
    static Result TrueAndFalsePassOnMatchingConditionsAndFailOtherwise()
    {
        Assert.True(true).Try();
        Assert.False(false).Try();
        Failed(Assert.True(false)).Try();
        return Failed(Assert.False(true));
    }

    [Test]
    static Result EqualComparesByTheStdEquality()
    {
        Assert.Equal(3, 3).Try();
        Assert.Equal("ab", "ab").Try();
        Assert.Equal((1, 2), (1, 2)).Try();
        Assert.Equal(Mood.Calm, Mood.Calm).Try();
        Failed(Assert.Equal(3, 4)).Try();
        Failed(Assert.Equal("ab", "ac")).Try();
        Failed(Assert.Equal((1, 2), (1, 3))).Try();
        return Failed(Assert.Equal(Mood.Calm, Mood.Angry));
    }

    [Test]
    static Result NotEqualFailsOnEqualValues()
    {
        Assert.NotEqual(3, 4).Try();
        Assert.NotEqual("a", "b").Try();
        Failed(Assert.NotEqual(3, 3)).Try();
        return Failed(Assert.NotEqual("a", "a"));
    }

    [Test]
    static Result NullAndNotNullInspectOptionals()
    {
        int? present = 4;
        int? absent = null;
        Assert.Null(absent).Try();
        Failed(Assert.Null(present)).Try();
        Assert.Equal(4, Assert.NotNull(present).Try()).Try();
        return Assert.True(Assert.NotNull(absent).IsError);
    }

    [Test]
    static Result ErrorComparesTheNameOfTheError()
    {
        Assert.Error(Fail(IoError.NotFound), Wrong()).Try();
        Failed(Assert.Error(Fail(IoError.AccessDenied), Wrong())).Try();
        Failed(Assert.Error(Fail(IoError.NotFound), Fine())).Try();
        Assert.Error(Fail(IoError.NotFound), Broken()).Try();
        Failed(Assert.Error(Fail(IoError.AccessDenied), Broken())).Try();
        Failed(Assert.Error(Fail(IoError.NotFound), Plain())).Try();
        Assert.Error(Mood.Angry, Upset()).Try();
        Failed(Assert.Error(Mood.Calm, Upset())).Try();
        return Failed(Assert.Error(Mood.Angry, Soothed()));
    }

    [Test]
    static Result OkGivesTheValueOrFails()
    {
        Assert.Ok(Fine()).Try();
        Failed(Assert.Ok(Wrong())).Try();
        Assert.Equal(6, Assert.Ok(Plain()).Try()).Try();
        Assert.True(Assert.Ok(Broken()).IsError).Try();
        Assert.Equal(5, Assert.Ok(Soothed()).Try()).Try();
        return Assert.True(Assert.Ok(Upset()).IsError);
    }
}
