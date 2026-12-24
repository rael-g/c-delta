using System.Text;
using System.Text.RegularExpressions;
using CDelta.Ir;

namespace CDelta.Backend.C;

internal sealed partial class CNames
{
    private const char InstanceOpening = '<';

    [GeneratedRegex("\"(?:\\\\.|[^\"\\\\])*\"|[A-Za-z_][A-Za-z0-9_.`]*")]
    private static partial Regex ReferenceToken();

    private const string FunctionPrefix = "cd_";
    private const string TypePrefix = "cd_T_";

    private readonly string[] _functionNames;
    private readonly string[] _structNames;
    private readonly string[] _globalNames;
    private readonly string[] _enumNames;
    private readonly string[] _unionNames;
    private readonly string[] _opaqueNames;
    private readonly HashSet<string> _taken = [];
    private readonly HashSet<int> _contextFunctions;
    private readonly HashSet<int> _implementations = [];
    private const string ImplementationPrefix = "cd_impl_";

    public CNames(Module module, string packageName, IReadOnlyDictionary<string, ImplementedDeclaration>? implemented = null)
    {
        _contextFunctions = ContextFunctions(module);
        _enumNames = new string[module.Enums.Count];
        for (int i = 0; i < module.Enums.Count; i++)
        {
            EnumDecl declaration = module.Enums[i];
            string name = TypePrefix + Mangle(module.Text(declaration.Name));
            _enumNames[i] = IsImported(module, declaration.Origin) ? module.Text(declaration.Origin.CName)
                : !declaration.ExportName.IsNone ? module.Text(declaration.ExportName)
                : name + "__" + CHash.Hash8(Qualified(module, declaration.Key, declaration.Origin));
            _taken.Add(_enumNames[i]);
        }

        _unionNames = new string[module.Unions.Count];
        for (int i = 0; i < module.Unions.Count; i++)
        {
            UnionDecl declaration = module.Unions[i];
            _unionNames[i] = TypePrefix + "union_" + Mangle(module.Text(declaration.Name)) + "__" + CHash.Hash8(Qualified(module, declaration.Key, Origin.FromSource(StringId.None)));
            _taken.Add(_unionNames[i]);
        }

        _globalNames = new string[module.Globals.Count];
        var globalsByName = new Dictionary<string, int>();
        for (int i = 0; i < module.Globals.Count; i++)
        {
            string name = module.Text(module.Globals[i].Name);
            globalsByName[name] = globalsByName.TryGetValue(name, out int count) ? count + 1 : 1;
        }

        for (int i = 0; i < module.Globals.Count; i++)
        {
            GlobalDecl global = module.Globals[i];
            string name = module.Text(global.Name);
            string cName = global.Linkage switch
            {
                LinkageKind.Export => module.Text(global.ExportName),
                LinkageKind.Extern => module.Text(global.Origin.CName),
                _ => FunctionPrefix + Mangle(name) + (globalsByName[name] > 1 ? "__" + CHash.Hash8(Qualified(module, global.Key, global.Origin)) : string.Empty),
            };
            _globalNames[i] = cName;
            _taken.Add(cName);
        }

        _structNames = new string[module.Structs.Count];
        var structsByName = new Dictionary<string, int>();
        for (int i = 0; i < module.Structs.Count; i++)
        {
            string name = module.Text(module.Structs[i].Name);
            structsByName[name] = structsByName.TryGetValue(name, out int count) ? count + 1 : 1;
        }

        for (int i = 0; i < module.Structs.Count; i++)
        {
            StructDecl declaration = module.Structs[i];
            string name = module.Text(declaration.Name);
            string mangled = TypePrefix + Mangle(name);
            _structNames[i] = IsImported(module, declaration.Origin)
                ? module.Text(declaration.Origin.CName)
                : !declaration.ExportName.IsNone ? module.Text(declaration.ExportName)
                : structsByName[name] > 1 ? mangled + "__" + CHash.Hash8(Qualified(module, declaration.Key, declaration.Origin)) : mangled;
            _taken.Add(_structNames[i]);
        }

        _opaqueNames = new string[module.Opaques.Count];
        for (int i = 0; i < module.Opaques.Count; i++)
        {
            OpaqueDecl declaration = module.Opaques[i];
            string mangled = TypePrefix + Mangle(module.Text(declaration.Name));
            _opaqueNames[i] = IsImported(module, declaration.Origin) ? module.Text(declaration.Origin.CName)
                : _taken.Contains(mangled) ? mangled + "__" + CHash.Hash8(Qualified(module, declaration.Key, declaration.Origin))
                : mangled;
            _taken.Add(_opaqueNames[i]);
        }

        _functionNames = new string[module.Functions.Count];
        var byName = new Dictionary<string, int>();
        for (int i = 0; i < module.Functions.Count; i++)
        {
            string name = module.Text(module.Functions[i].Name);
            byName[name] = byName.TryGetValue(name, out int count) ? count + 1 : 1;
        }

        for (int i = 0; i < module.Functions.Count; i++)
        {
            FunctionDecl function = module.Functions[i];
            string name = module.Text(function.Key) == IrTypes.LibcWriteStdoutKey
                ? CPrelude.LibcWriteStdout.Replace(CPrelude.PackageMarker, EscapePackage(packageName))
                : NameOf(module, function, byName[module.Text(function.Name)] > 1);
            if (function.Linkage == LinkageKind.Export && implemented?.ContainsKey(name) == true)
            {
                _implementations.Add(i);
                name = ImplementationPrefix + name;
            }

            _functionNames[i] = name;
            _taken.Add(name);
        }
    }

    public bool Implements(FunctionId id) => _implementations.Contains(id.Index);

    public static bool IsImported(Module module, Origin origin) =>
        origin.Kind == OriginKind.CHeader && module.Text(origin.CName).Length > 0;

    public string Function(FunctionId id) => _functionNames[id.Index];

    public string Struct(StructId id) => _structNames[id.Index];

    public string Enum(EnumId id) => _enumNames[id.Index];

    public string Union(UnionId id) => _unionNames[id.Index];

    public string Opaque(OpaqueId id) => _opaqueNames[id.Index];

    public string Global(GlobalId id) => _globalNames[id.Index];

    public bool TakesContext(FunctionId id) => _contextFunctions.Contains(id.Index);

    private static HashSet<int> ContextFunctions(Module module)
    {
        var found = new HashSet<int>();
        foreach (Body? body in module.Bodies)
        {
            foreach (Rvalue rvalue in body?.Rvalues ?? [])
            {
                if (rvalue.Kind == RvalueKind.ClosureMake)
                {
                    found.Add(rvalue.CalleeId);
                }
            }
        }

        foreach (ConstNode constant in module.Constants)
        {
            if (constant.Kind == ConstKind.Function && module.Types[constant.Type.Index].Kind == TypeKind.Closure)
            {
                found.Add((int)constant.Value);
            }
        }

        return found;
    }

    public bool IsTaken(string name) => _taken.Contains(name) || CKeywords.IsReserved(name);

    private static string NameOf(Module module, FunctionDecl function, bool shared)
    {
        switch (function.Linkage)
        {
            case LinkageKind.Export:
                return module.Text(function.ExportName);
            case LinkageKind.Extern:
            case LinkageKind.CMacro:
                return module.Text(function.Origin.CName);
        }

        var text = new StringBuilder(FunctionPrefix);
        text.Append(Mangle(module.Text(function.Name)));

        if (shared)
        {
            text.Append("__").Append(CHash.Hash8(Qualified(module, function.Key, function.Origin)));
        }

        return text.ToString();
    }

    private static string Qualified(Module module, StringId id, Origin origin)
    {
        string key = module.Text(id);
        int arguments = key.IndexOf(InstanceOpening, StringComparison.Ordinal);
        string head = arguments < 0 ? key : key[..arguments];
        if (origin.Kind == OriginKind.Source && module.PackageOf(head) == 0 && !Module.IsStructural(head))
        {
            head = Module.Qualify(module.Name, head);
        }

        return arguments < 0 ? head : head + QualifyReferences(module, key[arguments..]);
    }

    private static string QualifyReferences(Module module, string arguments) =>
        ReferenceToken().Replace(arguments, match =>
        {
            string key = match.Value.Trim('"');
            return IsRootDeclaration(module, key) ? IrPrinter.Reference(Module.Qualify(module.Name, key)) : match.Value;
        });

    private static bool IsRootDeclaration(Module module, string key) =>
        module.PackageOf(key) == 0
        && !Module.IsStructural(key)
        && (module.StructsByKey.TryGetValue(key, out StructId structure) && module.Structs[structure.Index].Origin.Kind == OriginKind.Source
            || module.EnumsByKey.TryGetValue(key, out EnumId enumeration) && module.Enums[enumeration.Index].Origin.Kind == OriginKind.Source
            || module.InterfacesByKey.ContainsKey(key)
            || module.UnionsByKey.ContainsKey(key)
            || module.FunctionsByKey.TryGetValue(key, out FunctionId function) && module.Functions[function.Index].Origin.Kind == OriginKind.Source
            || module.GlobalsByKey.TryGetValue(key, out GlobalId global) && module.Globals[global.Index].Origin.Kind == OriginKind.Source);

    public static string MangleSpelling(string spelling)
    {
        var text = new StringBuilder();
        foreach (char c in spelling)
        {
            if (c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_')
            {
                text.Append(c);
            }
            else if (c == '*')
            {
                text.Append("_p");
            }
            else if (c == ' ')
            {
                text.Append('_');
            }
            else
            {
                text.Append("_x").Append(((int)c).ToString("X2"));
            }
        }

        return text.ToString();
    }

    public static string EscapePackage(string packageName)
    {
        var text = new StringBuilder();
        AppendEscaped(text, packageName);
        return text.ToString();
    }

    private static string Mangle(string path)
    {
        var text = new StringBuilder();
        string[] segments = path.Split('.');
        for (int s = 0; s < segments.Length; s++)
        {
            if (s > 0)
            {
                text.Append('_');
            }

            AppendEscaped(text, segments[s]);
        }

        return text.ToString();
    }

    private static void AppendEscaped(StringBuilder text, string part)
    {
        foreach (char c in part)
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                text.Append(c);
            }
            else
            {
                text.Append("_x").Append(((int)c).ToString("X2"));
            }
        }
    }
}
