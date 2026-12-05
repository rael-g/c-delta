using System.Xml.Linq;

namespace CDelta.Driver;

internal static class RecipeDraft
{
    private const string SourcePattern = "*.c";
    private const string HeaderPattern = "*.h";
    private const string CMakeSuffix = ".cmake";
    private const string InputSuffix = ".in";
    private const string CMakeStyle = "CMake";
    private const string AutoconfStyle = "Autoconf";
    private const string Include = "Include";
    private const char ListSeparator = ';';

    private static readonly string[] _templatePatterns = ["*.h" + InputSuffix, "*.h" + CMakeSuffix];

    public static XDocument Of(string root)
    {
        var items = new XElement("ItemGroup");
        items.Add(Files(root, SourcePattern).Select(source => new XElement("CSource", new XAttribute(Include, source))));
        items.Add(Files(root, HeaderPattern)
            .Select(header => Path.GetDirectoryName(header) is { Length: > 0 } directory ? directory.Replace('\\', '/') : ".")
            .Distinct(StringComparer.Ordinal)
            .Select(directory => new XElement("CIncludeDir", new XAttribute(Include, directory))));
        items.Add(_templatePatterns.SelectMany(pattern => Files(root, pattern)).Select(template => Template(root, template)));
        return new XDocument(new XElement("Project", items));
    }

    private static XElement Template(string root, string template)
    {
        string full = Path.Combine(root, template);
        bool cmake = template.EndsWith(CMakeSuffix, StringComparison.Ordinal) || ConfigHeaders.UsesCMake(File.ReadAllText(full));
        return new XElement(
            "CConfigHeader",
            new XAttribute(Include, template),
            new XAttribute("Style", cmake ? CMakeStyle : AutoconfStyle),
            new XAttribute("Header", Path.GetFileNameWithoutExtension(template)),
            new XAttribute("Values", string.Join(ListSeparator, ConfigHeaders.Names(File.ReadLines(full), cmake))));
    }

    private static IEnumerable<string> Files(string root, string pattern) => Directory
        .EnumerateFiles(root, pattern, SearchOption.AllDirectories)
        .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
        .Order(StringComparer.Ordinal);
}
