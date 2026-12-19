using System.Text.RegularExpressions;
using System.Xml.Linq;
using CDelta.Diagnostics;

namespace CDelta.Driver;

public static partial class SolutionFile
{
    public const string XmlExtension = ".slnx";
    public const string TextExtension = ".sln";

    private const string ProjectExtension = ".csproj";
    private const string ProjectElement = "Project";
    private const string PathAttribute = "Path";

    public static bool IsSolution(string path) =>
        path.EndsWith(XmlExtension, StringComparison.OrdinalIgnoreCase) || path.EndsWith(TextExtension, StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<string>? Projects(string path, DiagnosticBag diagnostics)
    {
        string full = Path.GetFullPath(path);
        if (!File.Exists(full))
        {
            Report(diagnostics, path, "the solution does not exist");
            return null;
        }

        IEnumerable<string> written;
        try
        {
            written = full.EndsWith(XmlExtension, StringComparison.OrdinalIgnoreCase) ? Xml(full) : Text(full);
        }
        catch (System.Xml.XmlException exception)
        {
            Report(diagnostics, path, "the solution is not well formed: " + exception.Message);
            return null;
        }

        string directory = Path.GetDirectoryName(full)!;
        var projects = new List<string>();
        foreach (string item in written.Where(item => item.EndsWith(ProjectExtension, StringComparison.OrdinalIgnoreCase)))
        {
            string project = Path.GetFullPath(item.Replace('\\', '/'), directory);
            if (!projects.Contains(project, StringComparer.Ordinal))
            {
                projects.Add(project);
            }
        }

        return projects;
    }

    private static IEnumerable<string> Xml(string path) =>
        XDocument.Load(path).Descendants(ProjectElement).Select(element => (string?)element.Attribute(PathAttribute)).OfType<string>();

    private static IEnumerable<string> Text(string path) =>
        File.ReadLines(path).Select(line => ProjectLine().Match(line)).Where(match => match.Success).Select(match => match.Groups["path"].Value);

    private static void Report(DiagnosticBag diagnostics, string path, string note) =>
        diagnostics.Add(DiagnosticCode.CD0001, new Location(path, 0, 0), new Note(null, note));

    [GeneratedRegex("^Project\\(\"[^\"]*\"\\)\\s*=\\s*\"[^\"]*\"\\s*,\\s*\"(?<path>[^\"]*)\"")]
    private static partial Regex ProjectLine();
}
