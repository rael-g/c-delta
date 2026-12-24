using System.Text;

namespace CDelta.Driver;

internal static class DependencyFile
{
    private const string Continuation = " \\\n ";

    private static readonly string[] _nearestOnly = ["Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props"];
    private const string EditorConfigName = ".editorconfig";

    public static void Write(string path, IReadOnlyList<string> outputs, IEnumerable<string> read)
    {
        var text = new StringBuilder();
        text.Append(string.Join(' ', outputs.Select(Escaped))).Append(':');
        foreach (string file in read)
        {
            text.Append(Continuation).Append(Escaped(file));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, text.Append('\n').ToString());
    }

    public static IEnumerable<string> Declared(CompilerOptions options)
    {
        ProjectPlan? root = options.Plan;
        if (root is null)
        {
            return options.Files.SelectMany(file => Configuring(file).Append(file));
        }

        return new[] { root }.Concat(root.Dependencies ?? []).SelectMany(plan => new[]
        {
            plan.ProjectPath,
            plan.AssetsFile,
            plan.LinkerScript,
        }
            .OfType<string>()
            .Concat(plan.Sources)
            .Concat(plan.CSources.Select(source => source.Path))
            .Concat(plan.CppSources.Select(source => source.Path))
            .Concat(plan.AsmSources.Select(source => source.Path))
            .Concat(plan.Headers ?? [])
            .Concat(plan.Annotations ?? [])
            .Concat(plan.Projections ?? [])
            .Concat((plan.Inputs ?? []).Select(input => input.Path))
            .Concat((plan.Content ?? []).Select(content => content.Source))
            .Concat((plan.ConfigHeaders ?? []).Select(header => header.Template))
            .Concat(Configuring(plan.ProjectPath))
            .Concat(plan.Sources.SelectMany(Configuring).Where(file => Path.GetFileName(file) == EditorConfigName)));
    }

    private static IEnumerable<string> Configuring(string file)
    {
        var missing = new List<string>(_nearestOnly);
        for (string? directory = Path.GetDirectoryName(Path.GetFullPath(file)); directory is not null; directory = Path.GetDirectoryName(directory))
        {
            string editor = Path.Combine(directory, EditorConfigName);
            if (File.Exists(editor))
            {
                yield return editor;
            }

            foreach (string name in missing.Where(name => File.Exists(Path.Combine(directory, name))).ToList())
            {
                missing.Remove(name);
                yield return Path.Combine(directory, name);
            }
        }
    }

    private static string Escaped(string path)
    {
        var escaped = new StringBuilder();
        int backslashes = 0;
        foreach (char character in path)
        {
            if (character is ' ' or '#')
            {
                escaped.Append('\\', backslashes + 1);
            }
            else if (character == '$')
            {
                escaped.Append('$');
            }

            backslashes = character == '\\' ? backslashes + 1 : 0;
            escaped.Append(character);
        }

        return escaped.ToString();
    }
}
