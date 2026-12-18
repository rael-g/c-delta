namespace CDelta;

using System;

/// <summary>The functions whose meaning the compiler implements; the SDK imports them as static usings.</summary>
public static class Intrinsics
{
    /// <summary>Runs <c>body</c> when the enclosing block exits.</summary>
    public static void Defer(Action body) => throw null;

    /// <summary>Reports a compile error with a constant <c>message</c> when the call is reached at comptime or remains after folding.</summary>
    public static void CompileError(ReadOnlySpan<byte> message) => throw null;

    /// <summary>Reports a compile error with a constant <c>message</c> at <c>location</c>.</summary>
    public static void CompileError(ReadOnlySpan<byte> message, SourceLocation location) => throw null;

    /// <summary>Returns the bytes of the file at <c>path</c>, relative to the source file and inside the package, as static data.</summary>
    public static ReadOnlySpan<byte> Embed(ReadOnlySpan<byte> path) => throw null;

    /// <summary>Evaluates <c>expr</c> at comptime and returns its value as static data.</summary>
    public static T Comptime<T>(Func<T> expr) => throw null;

    /// <summary>Runs <c>block</c> at comptime.</summary>
    public static void Comptime(Action block) => throw null;

    /// <summary>Returns whether the memory of <c>a</c> and of <c>b</c> overlaps; at comptime, where memory has no addresses, it is false.</summary>
    public static bool Overlaps<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b) => throw null;

    /// <summary>Returns the payload of <c>r</c>, or returns its error from the enclosing function.</summary>
    public static T Try<T, E>(this Result<T, E> r) where E : struct, Enum => throw null;

    /// <summary>Returns the payload of <c>r</c>, or returns its error from the enclosing function.</summary>
    public static T Try<T>(this Result<T> r) => throw null;

    /// <summary>Returns the error of <c>r</c> from the enclosing function, if it has one.</summary>
    public static void Try(this Result r) => throw null;

    /// <summary>Runs <c>body</c> when the enclosing block exits by returning an error.</summary>
    public static void ErrDefer(Action body) => throw null;

    /// <summary>Runs <c>body</c>, which receives the error, when the enclosing block exits by returning an error.</summary>
    public static void ErrDefer(Action<Error> body) => throw null;

    /// <summary>Returns the payload of <c>r</c>, or <c>fallback</c> when it holds an error.</summary>
    public static T Catch<T, E>(this Result<T, E> r, T fallback) where E : struct, Enum => throw null;

    /// <summary>Returns the payload of <c>r</c>, or <c>fallback</c> when it holds an error.</summary>
    public static T Catch<T>(this Result<T> r, T fallback) => throw null;

    /// <summary>Converts a member of an error set to an <c>Error</c>.</summary>
    public static Error Fail<E>(E error) where E : struct, Enum => throw null;

    /// <summary>Writes the error return trace of the current thread to standard error.</summary>
    public static void PrintErrorTrace() => throw null;

    /// <summary>The operand of <c>throw</c> that marks a point the program never reaches.</summary>
    public static Exception Unreachable() => throw null;

    /// <summary>The operand of <c>throw</c> that panics with <c>message</c>.</summary>
    public static Exception Panic(ReadOnlySpan<byte> message) => throw null;
}
