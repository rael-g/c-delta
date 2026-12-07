namespace Std;

internal static unsafe class TestDir
{
    public const int Capacity = 512;

    public static Result<string> Fresh(byte* storage, string name)
    {
        string path = string.Format(new Span<byte>(storage, Capacity), $"/tmp/cdelta-stdtest-{name}").Try();
        _ = Directory.Delete(path, true);
        Directory.CreateDirectory(path).Try();
        return path;
    }

    public static Result<string> Child(byte* storage, string directory, string name) =>
        string.Format(new Span<byte>(storage, Capacity), $"{directory}/{name}");

    public static void Remove(string path)
    {
        _ = Directory.Delete(path, true);
    }
}
