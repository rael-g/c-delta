namespace CDelta;

public static class Interface<I>
{
    public static I Of<T>(ref T value) where T : I => throw null;
}
