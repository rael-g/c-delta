using System.Text;
using System.Text.RegularExpressions;
using CDelta.Ir;

namespace CDelta.Backend.C;

internal static partial class CHeaderWriter
{
    private const string GuardSuffix = "_H";
    private const int DefaultMajor = 1;

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex Identifier();

    public const string NameMarker = "@@CD_NAME@@";
    private const string ArgumentPrefix = "cd_a";

    public static (string Prototype, string Return) Declared(Module module, CNames names, FunctionId id)
    {
        FunctionDecl function = module.Functions[id.Index];
        List<string> parameters = [.. Enumerable.Range(0, function.Params.Count)
            .Select(i => Declare(module, names, module.Params[function.Params.Start + i].Type, ArgumentPrefix + i))];
        string list = parameters.Count == 0 ? "void" : string.Join(", ", parameters);
        return (Declare(module, names, function.Return, NameMarker + "(" + list + ")"), Declare(module, names, function.Return, string.Empty));
    }

    public static string Argument(int index) => ArgumentPrefix + index;

    public static string? Write(Module module, CNames names, string packageName, IReadOnlyDictionary<string, int>? dependencyMajors = null, IReadOnlyCollection<CImportDecl>? implementedImports = null)
    {
        List<EnumId> enums = [.. IrPrinter.OrderedEnums(module).Where(id => !module.Enums[id.Index].ExportName.IsNone && IsRoot(module, module.Enums[id.Index].Key))];
        List<StructId> structs = [.. IrPrinter.OrderedStructs(module).Where(id => !module.Structs[id.Index].ExportName.IsNone && IsRoot(module, module.Structs[id.Index].Key))];
        List<GlobalId> fields = [.. IrPrinter.OrderedGlobals(module).Where(id => IsExported(module.Globals[id.Index]) && IsRoot(module, module.Globals[id.Index].Key))];
        List<FunctionId> functions = [.. IrPrinter.OrderedFunctions(module).Where(id => IsExport(module.Functions[id.Index]) && IsRoot(module, module.Functions[id.Index].Key))];
        if (enums.Count + structs.Count + fields.Count + functions.Count == 0)
        {
            return null;
        }

        var needed = new Reached();
        foreach (StructId id in structs)
        {
            ReachStruct(module, id.Index, needed);
        }

        foreach (GlobalId id in fields)
        {
            Reach(module, module.Globals[id.Index].Type, needed);
        }

        foreach (FunctionId id in functions)
        {
            FunctionDecl function = module.Functions[id.Index];
            Reach(module, function.Return, needed);
            for (int i = 0; i < function.Params.Count; i++)
            {
                Reach(module, module.Params[function.Params.Start + i].Type, needed);
            }
        }

        string guard = Guard(packageName);
        var text = new StringBuilder();
        text.Append("#ifndef ").Append(guard).Append("\n#define ").Append(guard).Append("\n\n");
        text.Append("#include <stdint.h>\n#include <stddef.h>\n#include <stdbool.h>\n\n");
        int preamble = text.Length;
        IEnumerable<CImportDecl> imports = needed.Imports.Order().Select(index => module.CImports[index]).Concat(implementedImports ?? []);
        if (CBackend.ImportLines(imports) is { Length: > 0 } included)
        {
            text.Append(included).Append('\n');
        }

        text.Append("#ifdef __cplusplus\nextern \"C\" {\n#endif\n\n");
        foreach (EnumId id in IrPrinter.OrderedEnums(module).Where(id => needed.Enums.Contains(id.Index)))
        {
            EnumDecl declaration = module.Enums[id.Index];
            if (DependencyGuard(module, declaration.Key, declaration.ExportName, dependencyMajors) is { } own)
            {
                var block = new StringBuilder();
                WriteEnum(module, names, id, block);
                text.Append(Guarded(own, block.ToString()));
            }
        }

        foreach (EnumId id in enums)
        {
            WriteEnum(module, names, id, text);
        }

        foreach (OpaqueId id in IrPrinter.OrderedOpaques(module).Where(id => needed.Opaques.Contains(id.Index)))
        {
            text.Append(CTypes.ForwardDeclaration(names.Opaque(id))).Append('\n');
        }

        WriteStructs(
            module,
            names,
            structs,
            needed,
            id => DependencyGuard(module, module.Structs[id.Index].Key, module.Structs[id.Index].ExportName, dependencyMajors),
            text);
        foreach (GlobalId id in fields)
        {
            GlobalDecl global = module.Globals[id.Index];
            WriteDoc(module, global.Attributes, text);
            text.Append("extern ").Append(Declare(module, names, global.Type, module.Text(global.ExportName))).Append(";\n");
        }

        if (fields.Count > 0)
        {
            text.Append('\n');
        }

        foreach (FunctionId id in functions.Where(id => !names.Implements(id)))
        {
            WriteDoc(module, module.Functions[id.Index].Attributes, text);
            text.Append(Prototype(module, names, id)).Append(";\n");
        }

        text.Append("\n#ifdef __cplusplus\n}\n#endif\n\n#endif\n");
        string written = text.ToString();
        if (written.Contains("cd_f16", StringComparison.Ordinal))
        {
            string halves = module.Target is { NativeF16: false }
                ? CPrelude.EmulatedF16
                : CPrelude.NativeF16;
            text.Insert(preamble, halves + "\n");
        }

        if (written.Contains("cd_i128", StringComparison.Ordinal) || written.Contains("cd_u128", StringComparison.Ordinal))
        {
            text.Insert(preamble, (module.Target is { NativeInt128: false } ? CPrelude.EmulatedInt128 : CPrelude.NativeInt128) + "\n");
        }

        return text.ToString();
    }

    private static bool IsExport(FunctionDecl function) =>
        function.Linkage == LinkageKind.Export && function.Origin.Kind != OriginKind.Synthetic;

    private static bool IsRoot(Module module, StringId key) => module.PackageOf(module.Text(key)) == 0;

    private static bool IsExported(GlobalDecl global) => global.Linkage == LinkageKind.Export;

    private static void WriteDoc(Module module, IdRange attributes, StringBuilder text)
    {
        if (ModuleBuilder.DocOf(module, attributes) is not { } doc)
        {
            return;
        }

        string[] lines = [.. doc.Split('\n').Select(line => line.Replace("*/", "* /", StringComparison.Ordinal))];
        if (lines.Length == 1)
        {
            text.Append("/* ").Append(lines[0]).Append(" */\n");
            return;
        }

        text.Append("/*\n");
        foreach (string line in lines)
        {
            text.Append(line.Length == 0 ? " *" : " * " + line).Append('\n');
        }

        text.Append(" */\n");
    }

    private static string Guard(string packageName) => CNames.EscapePackage(packageName) + GuardSuffix;

    private static void WriteEnum(Module module, CNames names, EnumId id, StringBuilder text)
    {
        EnumDecl declaration = module.Enums[id.Index];
        WriteDoc(module, declaration.Attributes, text);
        text.Append("typedef ").Append(CTypes.Spell(module, names, declaration.Underlying)).Append(' ').Append(names.Enum(id)).Append(";\n");
        if (declaration.Members.Count > 0)
        {
            text.Append("enum { ");
            for (int i = 0; i < declaration.Members.Count; i++)
            {
                EnumMember member = module.EnumMembers[declaration.Members.Start + i];
                text.Append(i > 0 ? ", " : string.Empty).Append(module.Text(member.Name)).Append(" = ").Append(member.Value);
            }

            text.Append(" };\n");
        }

        text.Append('\n');
    }

    private static void WriteStructs(Module module, CNames names, List<StructId> exported, Reached needed, Func<StructId, string?> guardOf, StringBuilder text)
    {
        if (needed.Structs.Count == 0)
        {
            return;
        }

        var writer = new CStructWriter(module, names);
        List<StructId> order = [.. writer.DependencyOrder().Where(id => needed.Structs.Contains(id.Index))];
        foreach (StructId id in order)
        {
            if (CNames.IsImported(module, module.Structs[id.Index].Origin))
            {
                continue;
            }

            WriteDoc(module, module.Structs[id.Index].Attributes, text);
            text.Append("typedef struct ").Append(names.Struct(id)).Append(' ').Append(names.Struct(id)).Append(";\n");
        }

        var declared = new HashSet<string>();
        foreach (StructId id in order)
        {
            StructDecl declaration = module.Structs[id.Index];
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                TypeId field = module.Fields[declaration.Fields.Start + i].Type;
                if (IsFunctionPointer(module, field))
                {
                    CTypes.DeclareSignatureAggregates(module, names, field, declared, text);
                }
            }
        }

        text.Append('\n');
        List<(int ArrayType, int Struct)> typeOrder = [.. writer.TypeOrder(order)
            .Where(entry => entry.ArrayType >= 0 ? needed.Types.Contains(entry.ArrayType) : needed.Structs.Contains(entry.Struct))];
        text.Append(writer.Definitions(typeOrder, guardOf, declared));
        foreach (StructId id in exported)
        {
            text.Append("_Static_assert(sizeof(").Append(names.Struct(id)).Append(") == ").Append(module.Structs[id.Index].Size)
                .Append(", \"layout of ").Append(names.Struct(id)).Append("\");\n");
        }

        text.Append('\n');
    }

    private static bool IsFunctionPointer(Module module, TypeId type)
    {
        TypeNode node = module.Types[type.Index];
        return node.Kind == TypeKind.Fn || node.Kind == TypeKind.Ptr && IsFunctionPointer(module, new TypeId(node.A));
    }

    public static string Guarded(string guard, string declarations) =>
        "#ifndef " + guard + "\n#define " + guard + "\n" + declarations + "#endif\n\n";

    private static string? DependencyGuard(Module module, StringId key, StringId exportName, IReadOnlyDictionary<string, int>? majors)
    {
        int package = module.PackageOf(module.Text(key));
        if (package == 0 || exportName.IsNone)
        {
            return null;
        }

        string name = module.Packages[package];
        int major = majors is not null && majors.TryGetValue(name, out int declared) ? declared : DefaultMajor;
        return CNames.EscapePackage(name) + "_" + CNames.EscapePackage(module.Text(exportName)) + "_V" + major + GuardSuffix;
    }

    private static void ReachStruct(Module module, int index, Reached needed)
    {
        if (!needed.Structs.Add(index))
        {
            return;
        }

        StructDecl declaration = module.Structs[index];
        if (needed.Import(module, declaration.Origin))
        {
            return;
        }

        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            Reach(module, module.Fields[declaration.Fields.Start + i].Type, needed);
        }
    }

    private static void Reach(Module module, TypeId type, Reached needed)
    {
        TypeNode node = module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Struct:
                ReachStruct(module, node.A, needed);
                break;
            case TypeKind.Enum:
                needed.Enums.Add(node.A);
                needed.Import(module, module.Enums[node.A].Origin);
                break;
            case TypeKind.Opaque:
                if (!needed.Import(module, module.Opaques[node.A].Origin))
                {
                    needed.Opaques.Add(node.A);
                }

                break;
            case TypeKind.Ptr:
                Reach(module, new TypeId(node.A), needed);
                break;
            case TypeKind.Array or TypeKind.Optional or TypeKind.Result:
                if (needed.Types.Add(type.Index))
                {
                    Reach(module, new TypeId(node.A), needed);
                }

                break;
            case TypeKind.Fn:
                SigNode sig = module.Sigs[node.A];
                Reach(module, sig.Return, needed);
                foreach (int item in module.TypeLists[sig.Params.Index])
                {
                    Reach(module, SigParam.Decode(item).Type, needed);
                }

                break;
        }
    }

    private static string Prototype(Module module, CNames names, FunctionId id)
    {
        FunctionDecl function = module.Functions[id.Index];
        var parameters = new List<string>();
        for (int i = 0; i < function.Params.Count; i++)
        {
            ParamDecl parameter = module.Params[function.Params.Start + i];
            string name = module.Text(parameter.Name);
            parameters.Add(Declare(module, names, parameter.Type, Identifier().IsMatch(name) && !CKeywords.IsReserved(name) ? name : string.Empty));
        }

        if (function.Variadic)
        {
            parameters.Add("...");
        }

        string list = parameters.Count == 0 ? "void" : string.Join(", ", parameters);
        return Declare(module, names, function.Return, names.Function(id) + "(" + list + ")");
    }

    public static string Declare(Module module, CNames names, TypeId type, string inner)
    {
        TypeNode node = module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Ptr when IsFunctionPointer(module, type):
                string qualifiers = (node.Flags.HasFlag(TypeFlags.Const) ? " const" : string.Empty) + (node.Flags.HasFlag(TypeFlags.Volatile) ? " volatile" : string.Empty);
                string separator = qualifiers.Length > 0 && inner.Length > 0 ? " " : string.Empty;
                return Declare(module, names, new TypeId(node.A), "*" + qualifiers.TrimStart() + separator + inner);
            case TypeKind.Fn:
                SigNode sig = module.Sigs[node.A];
                var parameters = new List<string>();
                foreach (int item in module.TypeLists[sig.Params.Index])
                {
                    parameters.Add(Declare(module, names, SigParam.Decode(item).Type, string.Empty));
                }

                string list = parameters.Count == 0 ? "void" : string.Join(", ", parameters);
                return Declare(module, names, sig.Return, "(*" + inner + ")(" + list + ")");
            default:
                string spelled = CTypes.Spell(module, names, type);
                return inner.Length == 0 ? spelled : spelled + " " + inner;
        }
    }

    private sealed class Reached
    {
        public HashSet<int> Structs { get; } = [];

        public HashSet<int> Types { get; } = [];

        public HashSet<int> Enums { get; } = [];

        public HashSet<int> Imports { get; } = [];

        public HashSet<int> Opaques { get; } = [];

        public bool Import(Module module, Origin origin)
        {
            if (!CNames.IsImported(module, origin) || origin.ImportId < 0)
            {
                return false;
            }

            Imports.Add(origin.ImportId);
            return true;
        }
    }
}
