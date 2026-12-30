using System.Xml.Linq;
using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver;

public sealed record StdCLibrary(string Name, string Root, IReadOnlyList<string> Sources, IReadOnlyList<string> IncludeDirectories);

public sealed record StdC(string Root, IReadOnlyList<StdCLibrary> Libraries)
{
    private const string ReferenceElement = "SourceReference";
    private const string HeaderPattern = "*.h";

    public IReadOnlyList<string> Sources => [.. LibraryLocator.StdCSources(Root), .. Libraries.SelectMany(library => library.Sources)];

    public IReadOnlyList<string> IncludeDirectories => [.. Libraries.SelectMany(library => library.IncludeDirectories)];

    public static StdC? Load(IProcessRunner runner, Func<string, string?> environment, DiagnosticBag diagnostics)
    {
        string root = LibraryLocator.StdRoot(environment);
        string references = LibraryLocator.StdReferences(root);
        var libraries = new List<StdCLibrary>();
        foreach (XElement item in XElement.Load(references).Descendants(ReferenceElement))
        {
            string? Set(string name) => item.Attribute(name)?.Value;
            var reference = new SourceReference(Set("Include")!, Set("Url"), null, Set("Sources"), Set("IncludeDirs"), null, null, null, Set("Hash"));
            if (SourceCache.Fetch(runner, reference, references, environment, diagnostics) is not { } content)
            {
                return null;
            }

            libraries.Add(new StdCLibrary(
                reference.Name,
                content,
                [.. SourceGlob.Files(content, reference.Sources)],
                [.. SourceGlob.Split(reference.IncludeDirs).Select(directory => Path.GetFullPath(directory, content))]));
        }

        return new StdC(root, libraries);
    }

    public string Carried(string path)
    {
        StdCLibrary? library = Libraries.FirstOrDefault(item => path.StartsWith(item.Root + Path.DirectorySeparatorChar, StringComparison.Ordinal));
        string prefix = library is null ? LibraryLocator.StdPackage : LibraryLocator.StdPackage + "/" + library.Name;
        return prefix + "/" + Path.GetRelativePath(library?.Root ?? Root, path).Replace('\\', '/');
    }

    public IReadOnlyList<string> Files =>
        [
            .. Sources,
            .. IncludeDirectories.SelectMany(directory => Directory.EnumerateFiles(directory, HeaderPattern, SearchOption.AllDirectories)),
            .. Libraries.SelectMany(library => LicenseFiles.In(library.Root)),
        ];
}
