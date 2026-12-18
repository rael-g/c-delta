using System;

namespace CDelta;

/// <summary>Constants the compiler supplies at comptime.</summary>
public static class Builtin
{
    /// <summary>The target operating system.</summary>
    public static Os Os => throw null;

    /// <summary>The target architecture.</summary>
    public static Arch Arch => throw null;

    /// <summary>The target ABI.</summary>
    public static Abi Abi => throw null;

    /// <summary>The build mode.</summary>
    public static BuildMode Mode => throw null;

    /// <summary>The byte order of the target.</summary>
    public static Endian Endian => throw null;

    /// <summary>The size of a pointer on the target, in bytes.</summary>
    public static int PointerSize => throw null;

    /// <summary>Whether the build links the C library.</summary>
    public static bool LinkLibC => throw null;

    /// <summary>Whether the build is a test build.</summary>
    public static bool IsTest => throw null;

    /// <summary>Whether the function that reads it has safety checks.</summary>
    public static bool SafetyChecks => throw null;

    /// <summary>The allocator of comptime evaluation; reading it in code compiled for run time is an error.</summary>
    public static IAllocator ComptimeAllocator => throw null;

    /// <summary>Reads the build option <c>name</c>, a constant, as <c>T</c>.</summary>
    public static T Option<T>(ReadOnlySpan<byte> name) => throw null;
}
