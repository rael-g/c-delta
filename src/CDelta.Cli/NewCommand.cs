namespace CDelta.Cli;

internal static class NewCommand
{
    private const int InvalidInvocation = 2;
    private const string LibraryTemplate = "classlib";
    private const string TestName = "test";

    public static int Run(string[] args, string directory)
    {
        string? name = null;
        string? output = null;
        string? project = null;
        for (int i = 2; i < args.Length; i++)
        {
            bool valued = i + 1 < args.Length;
            if (args[i] is "-n" or "--name" && valued)
            {
                name = args[++i];
            }
            else if (args[i] is "-o" or "--output" && valued)
            {
                output = args[++i];
            }
            else if (args[i] == "--project" && valued && args[1] == TestName)
            {
                project = args[++i];
            }
            else
            {
                Console.Error.WriteLine(CommandLine.Usage);
                return InvalidInvocation;
            }
        }

        if (args[1] == TestName)
        {
            return TestTemplate.Run(Path.GetFullPath(output ?? string.Empty, directory), name, project, directory);
        }

        string target = Path.GetFullPath(output ?? name ?? string.Empty, directory);
        Directory.CreateDirectory(target);
        return InitCommand.Run(target, args[1] == LibraryTemplate);
    }
}
