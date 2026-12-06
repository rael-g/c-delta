namespace System.Runtime.CompilerServices;

/// <summary>Reinterpretation and raw reference operations with no checks.</summary>
public static unsafe class Unsafe
{
    /// <summary>Reinterprets a reference to <c>TFrom</c> as a reference to <c>TTo</c> at the same address.</summary>
    public static ref TTo As<TFrom, TTo>(ref TFrom source) => throw null;

    /// <summary>Returns a reference <c>elementOffset</c> elements of <c>T</c> past <c>source</c>.</summary>
    public static ref T Add<T>(ref T source, int elementOffset) => throw null;

    /// <summary>Returns a writable reference to the memory <c>source</c> refers to.</summary>
    public static ref T AsRef<T>(scoped ref readonly T source) => throw null;

    /// <summary>Returns a reference to the <c>T</c> at <c>source</c>.</summary>
    public static ref T AsRef<T>(void* source) => throw null;

    /// <summary>Returns a null reference.</summary>
    public static ref T NullRef<T>() => throw null;

    /// <summary>Returns whether <c>source</c> is a null reference.</summary>
    public static bool IsNullRef<T>(ref readonly T source) => throw null;

    /// <summary>Returns the size of <c>T</c> in bytes.</summary>
    public static int SizeOf<T>() => throw null;

    /// <summary>Returns the address of <c>value</c>.</summary>
    public static void* AsPointer<T>(ref readonly T value) => throw null;

    /// <summary>Leaves <c>value</c> uninitialized.</summary>
    public static void SkipInit<T>(out T value) => throw null;

    /// <summary>Reinterprets the bits of <c>source</c>, whose type has the size of <c>TTo</c>, as a <c>TTo</c>.</summary>
    public static TTo BitCast<TFrom, TTo>(TFrom source) => throw null;
}
