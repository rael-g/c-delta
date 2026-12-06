namespace System.Runtime.CompilerServices;

public static unsafe class Unsafe
{
    public static ref TTo As<TFrom, TTo>(ref TFrom source) => throw null;

    public static ref T Add<T>(ref T source, int elementOffset) => throw null;

    public static ref T AsRef<T>(scoped ref readonly T source) => throw null;

    public static ref T AsRef<T>(void* source) => throw null;

    public static ref T NullRef<T>() => throw null;

    public static bool IsNullRef<T>(ref readonly T source) => throw null;

    public static int SizeOf<T>() => throw null;

    public static void* AsPointer<T>(ref readonly T value) => throw null;

    public static void SkipInit<T>(out T value) => throw null;

    public static TTo BitCast<TFrom, TTo>(TFrom source) => throw null;
}
