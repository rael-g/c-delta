using System.Text;
using CDelta.Core;
using CDelta.Toolchain;

namespace CDelta.Driver;

internal sealed class ObjectCache(string root, IToolchainProvider toolchain, string toolchainVersion, string compilerVersion, ISet<string>? read = null)
{
    private const string ObjectName = "object";
    private const string ManifestName = "manifest";
    private const string DependencyExtension = ".d";
    private const string ReplacedSuffix = ".old-";
    private const string TargetSeparator = ": ";
    private const char FieldSeparator = '\t';

    public ToolResult Compile(CompileRequest request)
    {
        string key = KeyOf(request);
        string entry = Path.Combine(root, key);
        if (TryLoad(entry, request.Output))
        {
            return new ToolResult(0, string.Empty, string.Empty, string.Empty);
        }

        string dependencies = request.Output + DependencyExtension;
        File.Delete(dependencies);
        ToolResult result = toolchain.Compile(request with { Dependencies = dependencies });
        if (result.ExitCode == 0)
        {
            read?.UnionWith(Included(dependencies));
            Store(key, request, dependencies);
        }

        return result;
    }

    private string KeyOf(CompileRequest request) => ImportCache.Key(
    [
        toolchain.Name,
        toolchainVersion,
        compilerVersion,
        request.Target,
        toolchain.TargetSpelling(request.Target),
        request.Mode.ToString(),
        $"{request.Cpp} {request.Assembly} {request.SharedLibrary} {request.FramePointers} {request.ExportsEverything} {request.Stripped} {request.PositionIndependent}",
        .. request.IncludeDirectories.Select(directory => "I" + directory),
        .. request.Defines.Select(define => "D" + define),
        .. (request.ExtraFlags ?? []).Select(flag => "F" + flag),
        ImportCache.Hash(File.ReadAllBytes(request.Source)),
    ]);

    private static IEnumerable<string> Included(string dependencies) =>
        File.Exists(dependencies) ? Prerequisites(File.ReadAllText(dependencies)).Select(Path.GetFullPath) : [];

    private bool TryLoad(string entry, string output)
    {
        try
        {
            string manifest = Path.Combine(entry, ManifestName);
            if (!File.Exists(manifest))
            {
                return false;
            }

            string[] lines = File.ReadAllLines(manifest);
            byte[] built = File.ReadAllBytes(Path.Combine(entry, ObjectName));
            if (lines.Length == 0 || ImportCache.Hash(built) != lines[0])
            {
                return false;
            }

            foreach (string line in lines.Skip(1))
            {
                string[] fields = line.Split(FieldSeparator, 2);
                if (fields.Length != 2 || !File.Exists(fields[1]) || ImportCache.Hash(File.ReadAllBytes(fields[1])) != fields[0])
                {
                    return false;
                }
            }

            File.WriteAllBytes(output, built);
            read?.UnionWith(lines.Skip(1).Select(line => line.Split(FieldSeparator, 2)[1]));
            CacheEviction.Touch(entry);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void Store(string key, CompileRequest request, string dependencies)
    {
        string temporary = Path.Combine(root, key + ".tmp-" + Guid.NewGuid().ToString("N"));
        try
        {
            if (!File.Exists(request.Output))
            {
                return;
            }

            byte[] built = File.ReadAllBytes(request.Output);
            string own = Path.GetFullPath(request.Source);
            IEnumerable<string> included = File.Exists(dependencies) ? Prerequisites(File.ReadAllText(dependencies)) : [];
            Directory.CreateDirectory(temporary);
            File.WriteAllBytes(Path.Combine(temporary, ObjectName), built);
            File.WriteAllLines(
                Path.Combine(temporary, ManifestName),
                [ImportCache.Hash(built), .. included.Select(Path.GetFullPath).Where(file => file != own && File.Exists(file)).Select(file => ImportCache.Hash(File.ReadAllBytes(file)) + FieldSeparator + file)]);
            string entry = Path.Combine(root, key);
            if (Directory.Exists(entry))
            {
                string replaced = entry + ReplacedSuffix + Guid.NewGuid().ToString("N");
                Directory.Move(entry, replaced);
                Directory.Delete(replaced, true);
            }

            Directory.Move(temporary, entry);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (Directory.Exists(temporary))
            {
                Directory.Delete(temporary, true);
            }
        }
    }

    internal static IReadOnlyList<string> Prerequisites(string rule)
    {
        int start = rule.IndexOf(TargetSeparator, StringComparison.Ordinal);
        var files = new List<string>();
        var current = new StringBuilder();
        for (int i = start < 0 ? rule.Length : start + TargetSeparator.Length; i < rule.Length; i++)
        {
            char next = i + 1 < rule.Length ? rule[i + 1] : '\0';
            if (rule[i] == '\\' && next is ' ' or '#')
            {
                current.Append(next);
                i++;
            }
            else if (rule[i] == '$' && next == '$')
            {
                current.Append('$');
                i++;
            }
            else if (char.IsWhiteSpace(rule[i]) || (rule[i] == '\\' && next is '\r' or '\n'))
            {
                if (current.Length > 0)
                {
                    files.Add(current.ToString());
                    current.Clear();
                }
            }
            else
            {
                current.Append(rule[i]);
            }
        }

        if (current.Length > 0)
        {
            files.Add(current.ToString());
        }

        return files;
    }
}
