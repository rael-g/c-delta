struct Guard : IDisposable
{
    public void Dispose()
    {
    }
}

static class Program
{
    static int Main()
    {
        using (var g = new Guard())
        {
        }

        using var h = new Guard();
        return 0;
    }
}
