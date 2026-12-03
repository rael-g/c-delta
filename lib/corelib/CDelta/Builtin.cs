using System;

namespace CDelta;

public static class Builtin
{
    public static Os Os => throw null;

    public static Arch Arch => throw null;

    public static Abi Abi => throw null;

    public static BuildMode Mode => throw null;

    public static Endian Endian => throw null;

    public static int PointerSize => throw null;

    public static bool LinkLibC => throw null;

    public static bool IsTest => throw null;

    public static bool SafetyChecks => throw null;

    public static IAllocator ComptimeAllocator => throw null;

    public static T Option<T>(ReadOnlySpan<byte> name) => throw null;
}
