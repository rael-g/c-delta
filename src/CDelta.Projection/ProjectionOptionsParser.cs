using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Projection;

public static class ProjectionOptionsParser
{
    private const int PrefixMinimumWords = 2;
    private const int CaseWords = 3;
    private const int NameWords = 3;
    private const int KeyWords = 2;
    private const string LibraryOption = "library";
    private const string CaseOption = "case";

    public static ProjectionOptions Parse(
        string path,
        string text,
        Module module,
        IReadOnlyList<ProjectionConstant> constants,
        IReadOnlyList<string> defaultPrefixes,
        DiagnosticBag diagnostics)
    {
        var options = new ProjectionOptions();
        HashSet<string> declared = DeclaredKeys(module, constants);
        Read(options, declared, module, path, text, false, diagnostics);
        return Finish(options, defaultPrefixes);
    }

    public static ProjectionOptions ParseForLanguage(
        (string Path, string Text) shared,
        (string Path, string Text) own,
        Module module,
        IReadOnlyList<ProjectionConstant> constants,
        IReadOnlyList<string> defaultPrefixes,
        DiagnosticBag diagnostics,
        bool zig = false)
    {
        var options = new ProjectionOptions();
        HashSet<string> declared = DeclaredKeys(module, constants);
        Read(options, declared, module, shared.Path, shared.Text, false, diagnostics);
        options.Types.Clear();
        var layer = new ProjectionOptions();
        Read(layer, declared, module, own.Path, own.Text, !zig, diagnostics, !zig);
        if (layer.HasPrefixes)
        {
            options.Prefixes.Clear();
        }

        Read(options, declared, module, own.Path, own.Text, !zig, new DiagnosticBag(), !zig);
        return Finish(options, defaultPrefixes);
    }

    private static ProjectionOptions Finish(ProjectionOptions options, IReadOnlyList<string> defaultPrefixes)
    {
        if (!options.HasPrefixes)
        {
            options.Prefixes.AddRange(defaultPrefixes);
        }

        options.Prefixes.Sort((a, b) => b.Length != a.Length ? b.Length.CompareTo(a.Length) : string.CompareOrdinal(a, b));
        return options;
    }

    private static void Read(ProjectionOptions options, HashSet<string> declared, Module module, string path, string text, bool library, DiagnosticBag diagnostics, bool cases = true)
    {
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            int comment = line.IndexOf('#', StringComparison.Ordinal);
            if (comment >= 0)
            {
                line = line[..comment];
            }

            string[] words = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                continue;
            }

            string? error = words[0] == LibraryOption ? ApplyLibrary(options, words, library)
                : words[0] == CaseOption && !cases ? "case is not read from the .zig.projection file"
                : Apply(options, words, declared, module, path, i + 1);
            if (error is not null)
            {
                diagnostics.Add(DiagnosticCode.CD6018, new Location(path, i + 1, 1), new Note(null, error));
            }
        }

    }

    private static string? ApplyLibrary(ProjectionOptions options, string[] words, bool allowed)
    {
        if (!allowed)
        {
            return "library is read only from the .csharp.projection file";
        }

        if (words.Length != KeyWords)
        {
            return "library takes a name";
        }

        options.Library = words[1];
        return null;
    }

    private static string? Apply(ProjectionOptions options, string[] words, HashSet<string> declared, Module module, string path, int line)
    {
        switch (words[0])
        {
            case "prefix":
                if (words.Length < PrefixMinimumWords)
                {
                    return "prefix needs at least one prefix";
                }

                if (!options.HasPrefixes)
                {
                    options.HasPrefixes = true;
                }

                for (int i = 1; i < words.Length; i++)
                {
                    options.Prefixes.Add(words[i]);
                }

                return null;
            case "case":
                if (words.Length != CaseWords || !TryKind(words[1], out NameKind kind) || !TryStyle(words[2], out CaseStyle style))
                {
                    return "case takes a kind (types, functions, members, fields or parameters) and a style (pascal, camel or keep)";
                }

                options.Styles[(int)kind] = style;
                return null;
            case "name":
                if (words.Length != NameWords)
                {
                    return "name takes a key and a name";
                }

                if (!NamesDeclaration(words[1], declared, module))
                {
                    return "the key '" + words[1] + "' names nothing";
                }

                options.Names[words[1]] = words[2];
                return null;
            case "free":
            case "skip":
                if (words.Length != KeyWords)
                {
                    return words[0] + " takes a key";
                }

                if (!NamesDeclaration(words[1], declared, module))
                {
                    return "the key '" + words[1] + "' names nothing";
                }

                (words[0] == "free" ? options.Free : options.Skip).Add(words[1]);
                return null;
            case "type":
                if (words.Length != NameWords)
                {
                    return "type takes a key and a type";
                }

                if (!module.StructsByKey.ContainsKey(words[1]))
                {
                    return "the key '" + words[1] + "' names no struct or union";
                }

                options.Types[words[1]] = new ProjectedType(words[2], path, line);
                return null;
            default:
                return "the option '" + words[0] + "' is not one of prefix, case, name, free, skip and type";
        }
    }

    private static bool TryKind(string text, out NameKind kind)
    {
        switch (text)
        {
            case "types":
                kind = NameKind.Types;
                return true;
            case "functions":
                kind = NameKind.Functions;
                return true;
            case "members":
                kind = NameKind.Members;
                return true;
            case "fields":
                kind = NameKind.Fields;
                return true;
            case "parameters":
                kind = NameKind.Parameters;
                return true;
            default:
                kind = default;
                return false;
        }
    }

    private static bool TryStyle(string text, out CaseStyle style)
    {
        switch (text)
        {
            case "pascal":
                style = CaseStyle.Pascal;
                return true;
            case "camel":
                style = CaseStyle.Camel;
                return true;
            case "keep":
                style = CaseStyle.Keep;
                return true;
            default:
                style = default;
                return false;
        }
    }

    private static bool NamesDeclaration(string key, HashSet<string> declared, Module module)
    {
        if (declared.Contains(key))
        {
            return true;
        }

        int dot = key.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0 || dot == key.Length - 1)
        {
            return false;
        }

        string owner = key[..dot];
        string member = key[(dot + 1)..];
        if (module.FunctionsByKey.TryGetValue(owner, out FunctionId function))
        {
            FunctionDecl declaration = module.Functions[function.Index];
            for (int i = 0; i < declaration.Params.Count; i++)
            {
                ParamDecl parameter = module.Params[declaration.Params.Start + i];
                if (module.Text(parameter.Name) == member || i.ToString(System.Globalization.CultureInfo.InvariantCulture) == member)
                {
                    return true;
                }
            }
        }

        if (module.StructsByKey.TryGetValue(owner, out StructId structure))
        {
            StructDecl declaration = module.Structs[structure.Index];
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                if (module.Text(module.Fields[declaration.Fields.Start + i].Name) == member)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static HashSet<string> DeclaredKeys(Module module, IReadOnlyList<ProjectionConstant> constants)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (string key in module.FunctionsByKey.Keys)
        {
            keys.Add(key);
        }

        foreach (string key in module.StructsByKey.Keys)
        {
            keys.Add(key);
        }

        foreach (string key in module.OpaquesByKey.Keys)
        {
            keys.Add(key);
        }

        foreach (string key in module.UnionsByKey.Keys)
        {
            keys.Add(key);
        }

        foreach (string key in module.GlobalsByKey.Keys)
        {
            keys.Add(key);
        }

        foreach (string key in module.EnumsByKey.Keys)
        {
            keys.Add(key);
            EnumDecl declaration = module.Enums[module.EnumsByKey[key].Index];
            for (int i = 0; i < declaration.Members.Count; i++)
            {
                keys.Add(module.Text(module.EnumMembers[declaration.Members.Start + i].Name));
            }
        }

        foreach (ProjectionConstant constant in constants)
        {
            keys.Add(constant.Name);
        }

        return keys;
    }
}
