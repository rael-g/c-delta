using System.Xml.Linq;
using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver;

internal static class RecipeLoader
{
    private const string ProjectExtension = ".csproj";

    private static readonly string[] _unsupported = ["PackageReference", "ProjectReference"];

    public static ProjectPlan? Load(IProcessRunner runner, string recipe, string root, string name, string target, string referrer, DiagnosticBag diagnostics)
    {
        if (!File.Exists(recipe))
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(referrer, 0, 0), new Note(null, "the Recipe " + recipe + " does not exist"));
            return null;
        }

        if (XDocument.Load(recipe).Descendants().FirstOrDefault(element => _unsupported.Contains(element.Name.LocalName)) is { } item)
        {
            diagnostics.Add(DiagnosticCode.CD9001, new Location(recipe, 0, 0), new Note(null, item.Name.LocalName + " in a recipe is not supported yet"));
            return null;
        }

        DirectoryInfo view = Directory.CreateTempSubdirectory("cdelta-recipe");
        try
        {
            foreach (string entry in Directory.GetFileSystemEntries(root))
            {
                string link = Path.Combine(view.FullName, Path.GetFileName(entry));
                if (Directory.Exists(entry))
                {
                    Directory.CreateSymbolicLink(link, entry);
                }
                else
                {
                    File.CreateSymbolicLink(link, entry);
                }
            }

            string wrapper = Path.Combine(view.FullName, name + ProjectExtension);
            new XDocument(new XElement(
                "Project",
                new XElement("PropertyGroup", new XElement("CDeltaTarget", target)),
                new XElement("Import", new XAttribute("Project", Path.GetFullPath(recipe))))).Save(wrapper);
            if (ProjectLoader.Load(runner, wrapper, diagnostics) is not { } plan)
            {
                return null;
            }

            string Moved(string path) => path.StartsWith(view.FullName, StringComparison.Ordinal) ? root + path[view.FullName.Length..] : path;
            return plan with
            {
                CSources = [.. plan.CSources.Select(source => (Moved(source.Path), source.Flags))],
                CppSources = [.. plan.CppSources.Select(source => (Moved(source.Path), source.Flags))],
                AsmSources = [.. plan.AsmSources.Select(source => (Moved(source.Path), source.Flags))],
                IncludeDirectories = [.. plan.IncludeDirectories.Select(Moved)],
                LibraryDirectories = [.. plan.LibraryDirectories.Select(Moved)],
                ConfigHeaders = [.. (plan.ConfigHeaders ?? []).Select(header => header with { Template = Moved(header.Template) })],
                SourceReferences = [.. (plan.SourceReferences ?? []).Select(reference => reference with
                {
                    Path = reference.Path is { } vendored ? Moved(vendored) : null,
                    Recipe = reference.Recipe is { } nested ? Path.GetFullPath(nested, root) : null,
                })],
                PackageReferences = [],
            };
        }
        finally
        {
            view.Delete(true);
        }
    }
}
