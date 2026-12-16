using Std;

enum LoadError { NotFound }

static class Program
{
    static Result<string> Load(IAllocator allocator, string path)
    {
        if (!File.Exists(path))
        {
            return Fail(LoadError.NotFound);
        }

        return File.ReadAllText(allocator, path).Try();
    }

    static Result<int> Settings(IAllocator allocator)
    {
        string text = Load(allocator, "settings.cfg").Try();
        return text.Bytes.Length;
    }

    static Result Main()
    {
        IAllocator allocator = Heap.C();
        Console.WriteLine($"settings {Settings(allocator).Try()}").Try();
        return default;
    }
}
