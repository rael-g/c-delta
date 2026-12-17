using System.Text;
using CDelta.Editor.Protocol;

namespace CDelta.Cli;

/// <summary>Formats sources with the formatter of <c>cdelta-editor</c>, the one the editor formats with.</summary>
internal static class FormatCommand
{
    private const string CheckOption = "--check";
    private const int Success = 0;
    private const int Unformatted = 1;
    private const int InvalidInvocation = 2;
    private static readonly string[] _extensions = [".cs", ".cdl"];
    private static readonly string[] _skipped = ["bin", "obj", "artifacts"];
    private static readonly byte[] _byteOrderMark = [0xEF, 0xBB, 0xBF];

    public static int Run(string[] arguments, string directory)
    {
        bool check = arguments.Contains(CheckOption);
        string[] paths = [.. arguments.Where(argument => argument != CheckOption)];
        if (paths.Any(path => path.StartsWith('-')))
        {
            Console.Error.WriteLine(CommandLine.Usage);
            return InvalidInvocation;
        }

        using var editor = new EditorClient(Environment.GetEnvironmentVariable, AppContext.BaseDirectory, message => Console.Error.WriteLine(message));
        int status = Success;
        foreach (string file in Sources(paths.Length == 0 ? [directory] : paths))
        {
            byte[] bytes = File.ReadAllBytes(file);
            bool marked = bytes.AsSpan().StartsWith(_byteOrderMark);
            string text = Encoding.UTF8.GetString(bytes.AsSpan(marked ? _byteOrderMark.Length : 0));
            string? formatted = FormatMessage.ResultText(editor.Request(FormatMessage.Method, FormatMessage.ToJson(Path.GetFullPath(file), text)));
            if (formatted is null)
            {
                Console.Error.WriteLine($"{file}: {EditorClient.ProgramName} did not format it");
                return InvalidInvocation;
            }

            if (formatted == text)
            {
                continue;
            }

            Console.WriteLine(file);
            if (check)
            {
                status = Unformatted;
            }
            else
            {
                File.WriteAllText(file, formatted, new UTF8Encoding(marked));
            }
        }

        return status;
    }

    private static IEnumerable<string> Sources(IEnumerable<string> paths)
    {
        foreach (string path in paths)
        {
            if (Directory.Exists(path))
            {
                foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
                {
                    string[] parts = Path.GetRelativePath(path, file).Split(Path.DirectorySeparatorChar);
                    if (_extensions.Contains(Path.GetExtension(file)) && !parts[..^1].Any(part => _skipped.Contains(part) || part.StartsWith('.')))
                    {
                        yield return file;
                    }
                }
            }
            else
            {
                yield return path;
            }
        }
    }
}
