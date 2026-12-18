namespace Std;

internal static unsafe class TestPath
{
    public const int Capacity = 512;

    public static Result<string> Child(byte* storage, string directory, string name) =>
        string.Format(new Span<byte>(storage, Capacity), $"{directory}/{name}");
}
