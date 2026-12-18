static class Program
{
    static int? Find(bool found) => found ? 5 : null;

    static int Main()
    {
        int? some = Find(true);
        int? none = Find(false);
        if (!some.HasValue || some.Value != 5) return 1;
        if (none.HasValue) return 2;
        return (none ?? 7) == 7 ? 0 : 3;
    }
}
