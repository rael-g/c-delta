using Std;

static class Program
{
    private const int ManyLines = 200000;

    static void Main()
    {
        int lines = Process.Args().Length > 1 ? 1 : ManyLines;
        for (int i = 0; i < lines; i++)
        {
            Console.WriteLine($"line {i}");
        }
    }
}
