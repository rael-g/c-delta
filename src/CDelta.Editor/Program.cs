namespace CDelta.Editor;

internal static class Program
{
    private static int Main() =>
        new EditorServer(Console.OpenStandardInput(), Console.OpenStandardOutput()).Run();
}
