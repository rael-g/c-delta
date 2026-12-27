using System.Text;
using System.Text.RegularExpressions;

namespace CDelta.Ir;

public static partial class IrPrinter
{
    private const string Indent = "  ";

    private static readonly HashSet<string> _keywords =
    [
        "module", "stage", "lowered", "instantiated", "final", "target", "source", "cimport", "struct", "enum",
        "union", "interface", "opaque", "global", "fn", "impl", "error", "layout", "size", "align", "minsize",
        "origin", "copy", "const", "fnref", "undef", "binop", "unop", "cast", "addr", "aggregate", "len", "tag",
        "haspayload", "errcode", "sizeof", "alignof", "offsetof", "call", "intrinsic", "comptime", "direct",
        "indirect", "closure", "dyn", "constrained", "param", "local", "live", "dead", "check", "goto", "branch",
        "switch", "return", "unreachable", "panic", "default", "trap", "wrap", "assume", "true", "false", "null",
        "bytes", "bits", "nullable", "many", "volatile", "ref", "out", "internal", "export", "extern", "weak",
        "inline", "always", "never", "cc", "safety", "on", "off", "type", "user", "temp", "to", "ptr", "slice",
        "array", "namespace", "partial", "unknown", "optional", "result", "errorset", "anyerror", "alloca", "zero", "fill", "void", "noreturn", "bool", "isize", "usize",
    ];

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$")]
    private static partial Regex BareReference();

    public static string Print(Module module)
    {
        var text = new StringBuilder();
        text.Append("module ").Append(Reference(module.Name)).Append(" stage ").Append(IrNames.Stage(module.Stage));
        if (module.Target is Target target)
        {
            text.Append(" target ").Append(target.Triple);
        }

        text.Append('\n');
        if (module.Sources.Count > 0)
        {
            text.Append('\n');
            for (int i = 0; i < module.Sources.Count; i++)
            {
                SourceFile file = module.Sources[i];
                text.Append("source ").Append(i + 1).Append(' ').Append(Quote(file.FullPath)).Append(' ')
                    .Append(Quote(file.DisplayPath)).Append('\n');
            }
        }

        text.Append('\n');
        for (int i = 0; i < module.Packages.Count; i++)
        {
            text.Append("package ").Append(i).Append(' ').Append(Quote(module.Packages[i])).Append('\n');
        }

        for (int i = 0; i < module.CImports.Count; i++)
        {
            PrintCImport(module.CImports[i], i + 1, text);
        }

        foreach (EnumId declaration in OrderedEnums(module))
        {
            text.Append('\n');
            PrintEnum(module, declaration, text);
        }

        foreach (StructId declaration in OrderedStructs(module))
        {
            text.Append('\n');
            PrintStruct(module, declaration, text);
        }

        foreach (UnionDecl union in module.Unions.OrderBy(candidate => module.Text(candidate.Key), StringComparer.Ordinal))
        {
            text.Append('\n');
            PrintUnion(module, union, text);
        }

        for (int i = 0; i < module.Interfaces.Count; i++)
        {
            text.Append('\n');
            PrintInterface(module, module.Interfaces[i], text);
        }

        foreach (OpaqueId opaque in OrderedOpaques(module))
        {
            text.Append('\n');
            OpaqueDecl declaration = module.Opaques[opaque.Index];
            text.Append("opaque ").Append(Reference(module.Text(declaration.Key)));
            PrintName(module, declaration.Key, declaration.Name, text);
            PrintOrigin(module, declaration.Origin, text);
            text.Append(' ').Append(Span(declaration.Span)).Append('\n');
        }

        foreach (GlobalId global in OrderedGlobals(module))
        {
            text.Append('\n');
            PrintGlobal(module, global, text);
        }

        if (module.ErrorNames.Count > 0)
        {
            text.Append('\n');
            foreach ((string name, int code) in module.ErrorNames)
            {
                text.Append("error ").Append(name).Append(" = ").Append(code).Append('\n');
            }
        }

        foreach (FunctionId function in OrderedFunctions(module))
        {
            text.Append('\n');
            PrintFunction(module, function, text);
        }

        foreach (ImplDecl impl in module.Impls)
        {
            text.Append('\n');
            PrintImpl(module, impl, text);
        }

        return text.ToString();
    }

    /// <summary>The declaration of one function, with its body, without source positions.</summary>
    public static string FunctionIdentity(Module module, FunctionId id) => Unplaced(text => PrintFunction(module, id, text));

    /// <summary>The declaration of one struct, without source positions or the layout computed from it.</summary>
    public static string StructIdentity(Module module, StructId id) => Unplaced(text => PrintStruct(module, id, text, false));

    /// <summary>The declaration of one enum, without source positions.</summary>
    public static string EnumIdentity(Module module, EnumId id) => Unplaced(text => PrintEnum(module, id, text));

    /// <summary>The declaration of one interface, without source positions.</summary>
    public static string InterfaceIdentity(Module module, InterfaceId id) => Unplaced(text => PrintInterface(module, module.Interfaces[id.Index], text));

    /// <summary>The declaration of one implementation.</summary>
    public static string ImplIdentity(Module module, int impl) => Unplaced(text => PrintImpl(module, module.Impls[impl], text));

    private static string Unplaced(Action<StringBuilder> print)
    {
        var text = new StringBuilder();
        print(text);
        return QuotedOrPosition().Replace(text.ToString(), match => match.Groups[1].Success ? match.Value : string.Empty);
    }

    [GeneratedRegex(@"(""(?:\\.|[^""\\])*"")|@[0-9]+:[0-9]+:[0-9]+")]
    private static partial Regex QuotedOrPosition();

    public static string TypeText(Module module, TypeId type)
    {
        TypeNode node = module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Ptr:
                StringBuilder pointer = new StringBuilder("ptr<").Append(TypeText(module, new TypeId(node.A))).Append('>');
                AppendFlag(pointer, node.Flags, TypeFlags.Nullable, "nullable");
                AppendFlag(pointer, node.Flags, TypeFlags.Const, "const");
                AppendFlag(pointer, node.Flags, TypeFlags.Volatile, "volatile");
                AppendFlag(pointer, node.Flags, TypeFlags.Many, "many");
                return pointer.ToString();
            case TypeKind.Slice:
                string slice = "slice<" + TypeText(module, new TypeId(node.A)) + ">";
                slice += node.Flags.HasFlag(TypeFlags.Const) ? " const" : string.Empty;
                return node.Flags.HasFlag(TypeFlags.Text) ? slice + " text" : slice;
            case TypeKind.Optional:
                return "optional<" + TypeText(module, new TypeId(node.A)) + ">";
            case TypeKind.Result:
                return "result<" + TypeText(module, new TypeId(node.A)) + ", " + TypeText(module, new TypeId(node.B)) + ">";
            case TypeKind.ErrorSet:
                return "errorset{" + string.Join(", ", module.TypeLists[node.A].Select(i => module.Strings[i])) + "}";
            case TypeKind.ErrorParam:
                return "errorset(" + TypeText(module, new TypeId(node.A)) + ")";
            case TypeKind.Unknown:
                return "unknown " + Quote(module.Strings[node.A]);
            case TypeKind.AnyError:
                return "anyerror";
            case TypeKind.Array:
                return "array<" + TypeText(module, new TypeId(node.A)) + ", " + node.B + ">";
            case TypeKind.Fn:
                return "fn" + SigText(module, new SigId(node.A));
            case TypeKind.Struct:
                int[] structArgs = IrTypes.StructTypeArgs(module, node);
                return "struct " + Reference(module.Text(module.Structs[node.A].Key))
                    + (structArgs.Length == 0 ? string.Empty : "<" + string.Join(", ", structArgs.Select(arg => TypeText(module, new TypeId(arg)))) + ">");
            case TypeKind.Enum:
                return "enum " + Reference(module.Text(module.Enums[node.A].Key));
            case TypeKind.Opaque:
                return "opaque " + Reference(module.Text(module.Opaques[node.A].Key));
            case TypeKind.Interface:
                int[] interfaceArgs = IrTypes.StructTypeArgs(module, node);
                return "interface " + Reference(module.Text(module.Interfaces[node.A].Key))
                    + (interfaceArgs.Length == 0 ? string.Empty : "<" + string.Join(", ", interfaceArgs.Select(arg => TypeText(module, new TypeId(arg)))) + ">");
            case TypeKind.Closure:
                return "closure" + SigText(module, new SigId(node.A));
            case TypeKind.Union:
                return "union " + Reference(module.Text(module.Unions[node.A].Key));
            case TypeKind.Dyn:
                return "dyn<" + TypeText(module, new TypeId(node.A)) + ">";
            case TypeKind.Param:
                return "param " + module.Strings[node.A];
            default:
                return IrTypes.Name(node.Kind);
        }
    }

    public static string SigText(Module module, SigId sig)
    {
        SigNode node = module.Sigs[sig.Index];
        var text = new StringBuilder("(");
        int[] items = module.TypeLists[node.Params.Index];
        for (int i = 0; i < items.Length; i++)
        {
            var parameter = SigParam.Decode(items[i]);
            if (i > 0)
            {
                text.Append(", ");
            }

            text.Append(IrNames.ParamMode(parameter.Mode)).Append(TypeText(module, parameter.Type));
        }

        if (node.Variadic)
        {
            text.Append(items.Length > 0 ? ", ..." : "...");
        }

        text.Append(") -> ").Append(IrNames.ParamMode(node.ReturnMode)).Append(TypeText(module, node.Return));
        if (node.Conv != CallConv.Default)
        {
            text.Append(" cc ").Append(IrNames.Conv(node.Conv));
        }

        return text.ToString();
    }

    private static void PrintName(Module module, StringId key, StringId name, StringBuilder text)
    {
        if (module.Text(name) != module.Text(key))
        {
            text.Append(" name ").Append(Quote(module.Text(name)));
        }
    }

    public static string Quote(string value) => QuoteBytes(Encoding.UTF8.GetBytes(value));

    public static string QuoteBytes(byte[] data)
    {
        var text = new StringBuilder("\"");
        foreach (byte b in data)
        {
            switch (b)
            {
                case (byte)'"':
                    text.Append("\\\"");
                    break;
                case (byte)'\\':
                    text.Append("\\\\");
                    break;
                case (byte)'\n':
                    text.Append("\\n");
                    break;
                case (byte)'\t':
                    text.Append("\\t");
                    break;
                case >= 0x20 and < 0x7F:
                    text.Append((char)b);
                    break;
                default:
                    text.Append("\\x").Append(b.ToString("X2"));
                    break;
            }
        }

        return text.Append('"').ToString();
    }

    public static string Reference(string key) =>
        BareReference().IsMatch(key) && !_keywords.Contains(key) ? key : Quote(key);

    public static List<FunctionId> OrderedFunctions(Module module)
    {
        var ids = new List<FunctionId>();
        for (int i = 0; i < module.Functions.Count; i++)
        {
            ids.Add(new FunctionId(i));
        }

        ids.Sort((a, b) => string.CompareOrdinal(
            module.Text(module.Functions[a.Index].Key),
            module.Text(module.Functions[b.Index].Key)));
        return ids;
    }

    public static List<EnumId> OrderedEnums(Module module)
    {
        var ids = new List<EnumId>();
        for (int i = 0; i < module.Enums.Count; i++)
        {
            ids.Add(new EnumId(i));
        }

        ids.Sort((a, b) => string.CompareOrdinal(
            module.Text(module.Enums[a.Index].Key),
            module.Text(module.Enums[b.Index].Key)));
        return ids;
    }

    private static void PrintEnum(Module module, EnumId id, StringBuilder text)
    {
        EnumDecl declaration = module.Enums[id.Index];
        for (int i = 0; i < declaration.Attributes.Count; i++)
        {
            PrintAttribute(module, module.Attributes[declaration.Attributes.Start + i], text);
        }

        text.Append("enum ").Append(Reference(module.Text(declaration.Key)));
        PrintName(module, declaration.Key, declaration.Name, text);
        PrintScope(module, declaration.Namespace, declaration.Partial, declaration.Declaring, text);
        text.Append(": ").Append(TypeText(module, declaration.Underlying));
        if (declaration.Exhaustive)
        {
            text.Append(" exhaustive");
        }

        if (!declaration.ExportName.IsNone)
        {
            text.Append(" export(").Append(Quote(module.Text(declaration.ExportName))).Append(')');
        }

        PrintOrigin(module, declaration.Origin, text);
        text.Append(' ').Append(Span(declaration.Span)).Append(" {\n");
        for (int i = 0; i < declaration.Members.Count; i++)
        {
            EnumMember member = module.EnumMembers[declaration.Members.Start + i];
            for (int j = 0; j < member.Attributes.Count; j++)
            {
                text.Append(Indent);
                PrintAttribute(module, module.Attributes[member.Attributes.Start + j], text);
            }

            text.Append(Indent).Append(module.Text(member.Name)).Append(" = ").Append(member.Value.ToString()).Append('\n');
        }

        text.Append("}\n");
    }

    public static List<OpaqueId> OrderedOpaques(Module module)
    {
        var ids = new List<OpaqueId>();
        for (int i = 0; i < module.Opaques.Count; i++)
        {
            ids.Add(new OpaqueId(i));
        }

        ids.Sort((a, b) => string.CompareOrdinal(
            module.Text(module.Opaques[a.Index].Key),
            module.Text(module.Opaques[b.Index].Key)));
        return ids;
    }

    private static void PrintCImport(CImportDecl import, int number, StringBuilder text)
    {
        text.Append('\n').Append("cimport ").Append(number).Append(" {\n");
        foreach (string header in import.Headers)
        {
            text.Append(Indent).Append("header ").Append(Quote(header)).Append('\n');
        }

        foreach (string define in import.Defines)
        {
            text.Append(Indent).Append("define ").Append(Quote(define)).Append('\n');
        }

        foreach (string include in import.IncludeDirs)
        {
            text.Append(Indent).Append("include ").Append(Quote(include)).Append('\n');
        }

        text.Append("}\n");
    }

    public static List<GlobalId> OrderedGlobals(Module module)
    {
        var ids = new List<GlobalId>();
        for (int i = 0; i < module.Globals.Count; i++)
        {
            ids.Add(new GlobalId(i));
        }

        ids.Sort((a, b) => string.CompareOrdinal(
            module.Text(module.Globals[a.Index].Key),
            module.Text(module.Globals[b.Index].Key)));
        return ids;
    }

    private static void PrintAttribute(Module module, AttributeNode attribute, StringBuilder text)
    {
        PrintInlineAttribute(module, attribute, text);
        text.Append('\n');
    }

    private static void PrintInlineAttribute(Module module, AttributeNode attribute, StringBuilder text)
    {
        text.Append("#[").Append(Reference(module.Text(attribute.Name)));
        if (!attribute.Type.IsNone)
        {
            text.Append(" : ").Append(TypeText(module, attribute.Type));
        }

        if (attribute.Args.Count > 0)
        {
            text.Append('(');
            for (int i = 0; i < attribute.Args.Count; i++)
            {
                AttributeArg argument = module.AttributeArgs[attribute.Args.Start + i];
                if (i > 0)
                {
                    text.Append(", ");
                }

                if (!argument.Name.IsNone)
                {
                    text.Append(module.Text(argument.Name)).Append('=');
                }

                PrintConstant(module, argument.Value, text);
            }

            text.Append(')');
        }

        text.Append(']');
    }

    private static void PrintGlobal(Module module, GlobalId id, StringBuilder text)
    {
        GlobalDecl global = module.Globals[id.Index];
        for (int i = 0; i < global.Attributes.Count; i++)
        {
            AttributeNode attribute = module.Attributes[global.Attributes.Start + i];
            PrintAttribute(module, attribute, text);
        }

        text.Append("global ").Append(Reference(module.Text(global.Key)));
        PrintName(module, global.Key, global.Name, text);
        if (global.TypeParams.Count > 0)
        {
            text.Append('<').Append(string.Join(
                ", ",
                Enumerable.Range(global.TypeParams.Start, global.TypeParams.Count).Select(i => "type " + module.Text(module.TypeParams[i]))))
                .Append('>');
        }

        text.Append(": ").Append(TypeText(module, global.Type));
        if (global.Mutable)
        {
            text.Append(" mutable");
        }

        if (global.ThreadLocal)
        {
            text.Append(" threadlocal");
        }

        switch (global.Linkage)
        {
            case LinkageKind.Export:
                text.Append(" export(").Append(Quote(module.Text(global.ExportName))).Append(')');
                if (global.ExportWeak)
                {
                    text.Append(" weak");
                }

                break;
            case LinkageKind.Extern:
                text.Append(" extern");
                break;
        }

        if (!global.Section.IsNone)
        {
            text.Append(" section ").Append(Quote(module.Text(global.Section)));
        }

        if (global.Alignment > 0)
        {
            text.Append(" align ").Append(global.Alignment);
        }

        if (global.ComptimeInitializer is { } initializer)
        {
            text.Append(" = comptime ").Append(Reference(module.Text(module.Functions[initializer.Index].Key)))
                .Append(TypeArguments(module, [.. Enumerable.Range(global.TypeParams.Start, global.TypeParams.Count)
                    .Select(i => new ModuleBuilder(module).ParamType(module.Text(module.TypeParams[i])).Index)]));
        }
        else if (!global.Initializer.IsNone)
        {
            text.Append(" = ");
            PrintConstant(module, global.Initializer, text);
        }

        PrintOrigin(module, global.Origin, text);
        text.Append(' ').Append(Span(global.Span)).Append('\n');
    }

    public static List<StructId> OrderedStructs(Module module)
    {
        var ids = new List<StructId>();
        for (int i = 0; i < module.Structs.Count; i++)
        {
            ids.Add(new StructId(i));
        }

        ids.Sort((a, b) => string.CompareOrdinal(
            module.Text(module.Structs[a.Index].Key),
            module.Text(module.Structs[b.Index].Key)));
        return ids;
    }

    private static void PrintStruct(Module module, StructId id, StringBuilder text, bool computedLayout = true)
    {
        StructDecl declaration = module.Structs[id.Index];
        bool layout = computedLayout || declaration.Origin.Kind == OriginKind.CHeader;
        for (int i = 0; i < declaration.Attributes.Count; i++)
        {
            AttributeNode attribute = module.Attributes[declaration.Attributes.Start + i];
            PrintAttribute(module, attribute, text);
        }

        text.Append("struct ").Append(Reference(module.Text(declaration.Key)));
        PrintName(module, declaration.Key, declaration.Name, text);
        if (declaration.TypeParams.Count > 0)
        {
            text.Append('<').Append(string.Join(
                ", ",
                Enumerable.Range(declaration.TypeParams.Start, declaration.TypeParams.Count).Select(i => "type " + module.Text(module.TypeParams[i]))))
                .Append('>');
        }

        PrintScope(module, declaration.Namespace, declaration.Partial, declaration.Declaring, text);
        text.Append(" layout ").Append(declaration.Layout switch
        {
            StructLayoutKind.C => "c",
            StructLayoutKind.Packed => "c.packed(" + declaration.Pack + ")",
            StructLayoutKind.Auto => "auto",
            _ => "explicit",
        });
        if (layout && declaration.Size != StructDecl.NotComputed)
        {
            text.Append(" size ").Append(declaration.Size).Append(" align ").Append(declaration.Alignment);
        }

        if (declaration.MinSize > 0)
        {
            text.Append(" minsize ").Append(declaration.MinSize);
        }

        if (declaration.MinAlign > 0)
        {
            text.Append(" minalign ").Append(declaration.MinAlign);
        }

        if (!declaration.ExportName.IsNone)
        {
            text.Append(" export(").Append(Quote(module.Text(declaration.ExportName))).Append(')');
        }

        PrintOrigin(module, declaration.Origin, text);
        text.Append(' ').Append(Span(declaration.Span)).Append(" {\n");
        bool offsets = layout || declaration.Layout == StructLayoutKind.Explicit;
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = module.Fields[declaration.Fields.Start + i];
            for (int j = 0; j < field.Attributes.Count; j++)
            {
                text.Append(Indent);
                PrintAttribute(module, module.Attributes[field.Attributes.Start + j], text);
            }

            text.Append(Indent).Append(module.Text(field.Name)).Append(": ").Append(TypeText(module, field.Type));
            if (field.Align > 0)
            {
                text.Append(" align ").Append(field.Align);
            }

            if (field.BitWidth != FieldDecl.NoBits)
            {
                text.Append(" bits ").Append(field.BitWidth);
                if (offsets && field.BitOffset != FieldDecl.NoBitOffset)
                {
                    text.Append(" at ").Append(field.BitOffset);
                }
            }
            else if (offsets && field.Offset != FieldDecl.NoOffset)
            {
                text.Append(" @").Append(field.Offset);
            }

            if (field.Span is { IsNone: false } placed)
            {
                text.Append(' ').Append(Span(placed));
            }

            text.Append('\n');
        }

        text.Append("}\n");
    }

    private static void AppendFlag(StringBuilder text, TypeFlags flags, TypeFlags flag, string word)
    {
        if (flags.HasFlag(flag))
        {
            text.Append(' ').Append(word);
        }
    }

    private static void PrintScope(Module module, StringId? space, bool partial, TypeId? declaring, StringBuilder text)
    {
        if (space is { IsNone: false } named)
        {
            text.Append(" namespace ").Append(Quote(module.Text(named)));
        }

        if (partial)
        {
            text.Append(" partial");
        }

        if (declaring is { IsNone: false } outer)
        {
            text.Append(" in ").Append(TypeText(module, outer));
        }
    }

    private static string Span(SourceSpan span) => "@" + (span.File.Index + 1) + ":" + span.Line + ":" + span.Column;

    private static void PrintUnion(Module module, UnionDecl union, StringBuilder text)
    {
        text.Append("union ").Append(Reference(module.Text(union.Key)));
        PrintName(module, union.Key, union.Name, text);
        PrintScope(module, union.Namespace, false, union.Declaring, text);
        text.Append(" of ").Append(TypeText(module, union.Interface));
        if (union.Size != UnionDecl.NotComputed)
        {
            text.Append(" tag ").Append(TypeText(module, union.Tag)).Append(" size ").Append(union.Size).Append(" align ").Append(union.Alignment);
        }

        text.Append(' ').Append(Span(union.Span)).Append(" {\n");
        for (int i = 0; i < union.Members.Count; i++)
        {
            text.Append(Indent).Append(TypeText(module, module.UnionMembers[union.Members.Start + i]));
            if (union.Size != UnionDecl.NotComputed)
            {
                text.Append(" = ").Append(UnionDecl.TagOf(i));
            }

            text.Append('\n');
        }

        text.Append("}\n");
    }

    private static void PrintInterface(Module module, InterfaceDecl declaration, StringBuilder text)
    {
        text.Append("interface ").Append(Reference(module.Text(declaration.Key)));
        PrintName(module, declaration.Key, declaration.Name, text);
        if (declaration.TypeParams.Count > 0)
        {
            text.Append('<').Append(string.Join(
                ", ",
                Enumerable.Range(declaration.TypeParams.Start, declaration.TypeParams.Count).Select(i => "type " + module.Text(module.TypeParams[i]))))
                .Append('>');
        }

        PrintScope(module, declaration.Namespace, declaration.Partial, declaration.Declaring, text);
        if (declaration.Thin)
        {
            text.Append(" thin");
        }

        if (declaration.Bases.Count > 0)
        {
            text.Append(" extends ").Append(string.Join(
                ", ",
                Enumerable.Range(declaration.Bases.Start, declaration.Bases.Count).Select(i => TypeText(module, module.InterfaceBases[i]))));
        }

        text.Append(' ').Append(Span(declaration.Span)).Append(" {\n");
        for (int i = 0; i < declaration.Methods.Count; i++)
        {
            InterfaceMethod method = module.InterfaceMethods[declaration.Methods.Start + i];
            text.Append(Indent).Append(method.IsStatic ? "static " : string.Empty).Append("fn ").Append(module.Text(method.Name))
                .Append(SigText(module, method.Sig));
            if (!method.Default.IsNone)
            {
                text.Append(" default ").Append(Reference(module.Text(module.Functions[method.Default.Index].Key)));
            }

            text.Append('\n');
        }

        text.Append("}\n");
    }

    private static void PrintImpl(Module module, ImplDecl impl, StringBuilder text)
    {
        text.Append("impl ").Append(Reference(module.Text(impl.Key))).Append(" = ").Append(TypeText(module, impl.Type)).Append(" : ")
            .Append(TypeText(module, impl.Interface)).Append(" {\n");
        for (int i = 0; i < impl.Methods.Count; i++)
        {
            ImplMethod method = module.ImplMethods[impl.Methods.Start + i];
            text.Append(Indent).Append(module.Text(method.Name)).Append(" = ")
                .Append(Reference(module.Text(module.Functions[method.Function.Index].Key)));
            if (!method.TypeArgs.IsNone)
            {
                text.Append('<').Append(string.Join(", ", module.TypeLists[method.TypeArgs.Index].Select(arg => TypeText(module, new TypeId(arg))))).Append('>');
            }

            text.Append('\n');
        }

        text.Append("}\n");
    }

    private static void PrintFunction(Module module, FunctionId id, StringBuilder text)
    {
        FunctionDecl function = module.Functions[id.Index];
        for (int i = 0; i < function.Attributes.Count; i++)
        {
            AttributeNode attribute = module.Attributes[function.Attributes.Start + i];
            PrintAttribute(module, attribute, text);
        }

        text.Append("fn ").Append(Reference(module.Text(function.Key)));
        PrintName(module, function.Key, function.Name, text);
        if (function.TypeParams.Count > 0)
        {
            text.Append('<').Append(string.Join(
                ", ",
                Enumerable.Range(function.TypeParams.Start, function.TypeParams.Count).Select(i => "type " + module.Text(module.TypeParams[i]))))
                .Append('>');
        }

        text.Append('(');
        for (int i = 0; i < function.Params.Count; i++)
        {
            ParamDecl parameter = module.Params[function.Params.Start + i];
            if (i > 0)
            {
                text.Append(", ");
            }

            for (int j = 0; j < parameter.Attributes.Count; j++)
            {
                PrintInlineAttribute(module, module.Attributes[parameter.Attributes.Start + j], text);
                text.Append(' ');
            }

            text.Append(module.Text(parameter.Name)).Append(": ").Append(parameter.Comptime ? "comptime " : string.Empty).Append(parameter.NoAlias ? "noalias " : string.Empty).Append(IrNames.ParamMode(parameter.Mode))
                .Append(TypeText(module, parameter.Type));
        }

        if (function.Variadic)
        {
            text.Append(function.Params.Count > 0 ? ", ..." : "...");
        }

        text.Append(") -> ").Append(IrNames.ParamMode(function.ReturnMode)).Append(TypeText(module, function.Return));
        if (function.Conv != CallConv.Default)
        {
            text.Append(" cc ").Append(IrNames.Conv(function.Conv));
        }

        switch (function.Linkage)
        {
            case LinkageKind.Export:
                text.Append(" export(").Append(Quote(module.Text(function.ExportName))).Append(')');
                if (function.ExportWeak)
                {
                    text.Append(" weak");
                }

                break;
            case LinkageKind.Extern:
                text.Append(" extern");
                break;
            case LinkageKind.CMacro:
                text.Append(" c.macro ").Append(function.MacroTemplate ? "template " : string.Empty).Append(Quote(module.Text(function.ExportName)));
                break;
        }

        if (!function.Section.IsNone)
        {
            text.Append(" section ").Append(Quote(module.Text(function.Section)));
        }

        if (function.Inline != InlineKind.Default)
        {
            text.Append(" inline ").Append(function.Inline == InlineKind.Always ? "always" : "never");
        }

        if (function.Safety != SafetyOverride.Default)
        {
            text.Append(" safety ").Append(function.Safety == SafetyOverride.On ? "on" : "off");
        }

        PrintOrigin(module, function.Origin, text);
        text.Append(' ').Append(Span(function.Span));
        Body? body = module.Bodies[id.Index];
        if (body is null)
        {
            text.Append('\n');
            return;
        }

        text.Append(" {\n");
        PrintBody(module, body, text);
        text.Append("}\n");
    }

    private static void PrintOrigin(Module module, Origin origin, StringBuilder text)
    {
        switch (origin.Kind)
        {
            case OriginKind.Source when !origin.Language.IsNone:
                text.Append(" origin source(").Append(module.Text(origin.Language)).Append(')');
                break;
            case OriginKind.CHeader:
                text.Append(" origin cheader(").Append(origin.ImportId).Append(", ")
                    .Append(Quote(module.Text(origin.CName))).Append(')');
                break;
            case OriginKind.CLibrary:
                text.Append(" origin clibrary(").Append(Quote(module.Text(origin.Library))).Append(", ")
                    .Append(Quote(module.Text(origin.CName))).Append(')');
                break;
            case OriginKind.Synthetic:
                text.Append(" origin synthetic");
                break;
        }
    }

    private static void PrintBody(Module module, Body body, StringBuilder text)
    {
        for (int i = 0; i < body.Locals.Count; i++)
        {
            LocalDecl local = body.Locals[i];
            text.Append(Indent).Append("local %").Append(i);
            if (!local.Name.IsNone)
            {
                text.Append(' ').Append(module.Text(local.Name));
            }

            text.Append(": ").Append(TypeText(module, local.Type)).Append(' ').Append(local.Kind switch
            {
                LocalKind.Param => "param",
                LocalKind.User => "user",
                _ => "temp",
            });
            if (!local.Span.IsNone)
            {
                text.Append(' ').Append(Span(local.Span));
            }

            text.Append('\n');
        }

        for (int b = 0; b < body.Blocks.Count; b++)
        {
            text.Append("bb").Append(b).Append(":\n");
            Block block = body.Blocks[b];
            foreach (StatementId statementId in block.Statements)
            {
                text.Append(Indent);
                PrintStatement(module, body, body.Statements[statementId.Index], text);
                text.Append('\n');
            }

            if (block.Terminator is Terminator terminator)
            {
                text.Append(Indent);
                PrintTerminator(module, body, terminator, text);
                text.Append('\n');
            }
        }
    }

    private static void PrintStatement(Module module, Body body, Statement statement, StringBuilder text)
    {
        switch (statement.Kind)
        {
            case StatementKind.Assign:
                PrintPlace(module, body, statement.Place, text);
                text.Append(" = ");
                PrintRvalue(module, body, statement.Rvalue, text);
                break;
            case StatementKind.Call:
                PrintRvalue(module, body, statement.Rvalue, text);
                break;
            case StatementKind.Intrinsic:
                PrintRvalue(module, body, statement.Rvalue, text);
                break;
            case StatementKind.Check:
                text.Append("check ").Append(IrNames.Check((CheckKind)statement.Aux)).Append(' ');
                PrintOperand(module, body, statement.Operand, text);
                text.Append(' ').Append(Quote(module.Text(statement.Message)));
                break;
            case StatementKind.Live:
                text.Append("live %").Append(statement.Aux);
                break;
            case StatementKind.TracePush:
                text.Append("trace.push");
                break;
            case StatementKind.TraceSave:
                text.Append("trace.save %").Append(statement.Aux);
                break;
            case StatementKind.FillUndef:
                text.Append("fill.undef ");
                PrintPlace(module, body, statement.Place, text);
                break;
            case StatementKind.TraceRestore:
                text.Append("trace.restore %").Append(statement.Aux);
                break;
            default:
                text.Append("dead %").Append(statement.Aux);
                break;
        }

        text.Append("  ").Append(Span(statement.Span));
    }

    private static void PrintTerminator(Module module, Body body, Terminator terminator, StringBuilder text)
    {
        switch (terminator.Kind)
        {
            case TermKind.Goto:
                text.Append("goto bb").Append(terminator.Then.Index);
                break;
            case TermKind.Branch:
                text.Append("branch ");
                PrintOperand(module, body, terminator.Operand, text);
                text.Append(" ? bb").Append(terminator.Then.Index).Append(" : bb").Append(terminator.Else.Index);
                break;
            case TermKind.Switch:
                text.Append("switch ");
                PrintOperand(module, body, terminator.Operand, text);
                text.Append(" [");
                for (int i = 0; i < terminator.Cases.Count; i++)
                {
                    SwitchCase item = body.SwitchCases[terminator.Cases.Start + i];
                    if (i > 0)
                    {
                        text.Append(' ');
                    }

                    PrintConstant(module, item.Value, text);
                    text.Append(" -> bb").Append(item.Target.Index);
                }

                text.Append("] default bb").Append(terminator.Else.Index);
                break;
            case TermKind.Return:
                text.Append("return");
                if (!terminator.Operand.IsNone)
                {
                    text.Append(' ');
                    PrintOperand(module, body, terminator.Operand, text);
                }

                break;
            case TermKind.Unreachable:
                text.Append("unreachable ").Append(terminator.Mode switch
                {
                    UnreachableMode.Trap => "trap",
                    UnreachableMode.Assume => "assume",
                    _ => "default",
                });
                break;
            default:
                text.Append("panic ");
                PrintOperand(module, body, terminator.Operand, text);
                break;
        }

        text.Append("  ").Append(Span(terminator.Span));
    }

    private static string TypeArguments(Module module, int[] arguments) =>
        arguments.Length == 0 ? string.Empty : "<" + string.Join(", ", arguments.Select(argument => TypeText(module, new TypeId(argument)))) + ">";

    private static void PrintPlace(Module module, Body body, PlaceId id, StringBuilder text)
    {
        Place place = body.Places[id.Index];
        string baseText = place.Base switch
        {
            PlaceBase.Local => "%" + place.Id,
            PlaceBase.Global => "global " + Reference(module.Text(module.Globals[place.Id].Key)) + TypeArguments(module, IrTyper.PlaceTypeArgs(module, place)),
            _ => "(*%" + place.Id + ")",
        };
        text.Append(baseText);
        for (int i = 0; i < place.Projections.Count; i++)
        {
            Projection projection = body.Projections[place.Projections.Start + i];
            switch (projection.Kind)
            {
                case ProjectionKind.Field:
                    text.Append(".field(").Append(projection.Value).Append(')');
                    break;
                case ProjectionKind.Index:
                    text.Append('[');
                    PrintOperand(module, body, new OperandId(projection.Value), text);
                    text.Append(']');
                    break;
                default:
                    text.Append(".payload(").Append(projection.Value).Append(')');
                    break;
            }
        }
    }

    private static void PrintOperand(Module module, Body body, OperandId id, StringBuilder text)
    {
        Operand operand = body.Operands[id.Index];
        switch (operand.Kind)
        {
            case OperandKind.Copy:
                text.Append("copy ");
                PrintPlace(module, body, new PlaceId(operand.A), text);
                break;
            case OperandKind.Const:
                text.Append("const ");
                PrintConstant(module, new ConstId(operand.A), text);
                break;
            case OperandKind.FnRef:
                text.Append("fnref ").Append(Reference(module.Text(module.Functions[operand.A].Key)));
                if (operand.B > 0)
                {
                    text.Append('<').Append(string.Join(", ", module.TypeLists[operand.B - 1].Select(arg => TypeText(module, new TypeId(arg))))).Append('>');
                }

                break;
            default:
                text.Append("undef ").Append(TypeText(module, new TypeId(operand.A)));
                break;
        }
    }

    public static string ConstantText(Module module, ConstId id)
    {
        var text = new StringBuilder();
        PrintConstant(module, id, text);
        return text.ToString();
    }

    private static void PrintConstant(Module module, ConstId id, StringBuilder text)
    {
        ConstNode constant = module.Constants[id.Index];
        text.Append(TypeText(module, constant.Type)).Append(' ');
        PrintValue(module, constant, text);
    }

    private static void PrintValue(Module module, ConstNode constant, StringBuilder text)
    {
        switch (constant.Kind)
        {
            case ConstKind.Int:
                text.Append(constant.Value.ToString());
                break;
            case ConstKind.Float:
                text.Append("bits ").Append(((ulong)constant.Value).ToString("x"));
                break;
            case ConstKind.Bool:
                text.Append(constant.Value != 0 ? "true" : "false");
                break;
            case ConstKind.Null:
                text.Append("null");
                break;
            case ConstKind.Type:
                text.Append("type ").Append(TypeText(module, new TypeId((int)constant.Value)));
                break;
            case ConstKind.Function:
                text.Append("fn ").Append(Reference(module.Text(module.Functions[(int)constant.Value].Key)));
                break;
            case ConstKind.Address:
                text.Append('&').Append(Reference(module.Text(module.Globals[(int)constant.Value].Key)));
                if (constant.Offset > 0)
                {
                    text.Append(" +").Append(constant.Offset);
                }

                break;
            case ConstKind.Dyn:
                text.Append("dyn ").Append(Reference(module.Text(module.Impls[(int)constant.Value].Key))).Append(", ");
                PrintValue(module, module.Constants[module.TypeLists[constant.Items.Index][0]], text);
                break;
            case ConstKind.Error:
                text.Append("error ").Append(module.Strings[(int)constant.Value]);
                break;
            case ConstKind.Bytes:
                text.Append("bytes ").Append(QuoteBytes(module.Bytes[constant.Bytes.Index]));
                break;
            case ConstKind.Aggregate:
                text.Append('{');
                int[] items = module.TypeLists[constant.Items.Index];
                for (int i = 0; i < items.Length; i++)
                {
                    if (i > 0)
                    {
                        text.Append(", ");
                    }

                    PrintValue(module, module.Constants[items[i]], text);
                }

                text.Append('}');
                break;
            default:
                text.Append("undef");
                break;
        }
    }

    private static void PrintRvalue(Module module, Body body, RvalueId id, StringBuilder text)
    {
        Rvalue rvalue = body.Rvalues[id.Index];
        switch (rvalue.Kind)
        {
            case RvalueKind.Use:
                PrintOperand(module, body, rvalue.A, text);
                break;
            case RvalueKind.Binop:
                var binop = (BinOp)rvalue.Op;
                text.Append("binop ").Append(IrNames.BinOp(binop)).Append(' ');
                if (IrNames.HasMode(binop))
                {
                    text.Append(IrNames.Mode(rvalue.Mode)).Append(' ');
                }

                PrintOperand(module, body, rvalue.A, text);
                text.Append(", ");
                PrintOperand(module, body, rvalue.B, text);
                break;
            case RvalueKind.Unop:
                var unop = (UnOp)rvalue.Op;
                text.Append("unop ").Append(IrNames.UnOp(unop)).Append(' ');
                if (unop == UnOp.Neg)
                {
                    text.Append(IrNames.Mode(rvalue.Mode)).Append(' ');
                }

                PrintOperand(module, body, rvalue.A, text);
                break;
            case RvalueKind.Cast:
                var cast = (CastKind)rvalue.Op;
                text.Append("cast ").Append(IrNames.Cast(cast)).Append(' ');
                if (IrNames.HasMode(cast))
                {
                    text.Append(IrNames.Mode(rvalue.Mode)).Append(' ');
                }

                PrintOperand(module, body, rvalue.A, text);
                text.Append(" to ").Append(TypeText(module, rvalue.Type));
                break;
            case RvalueKind.Addr:
                text.Append(rvalue.Aux != 0 ? "addr.mut " : "addr ");
                PrintPlace(module, body, rvalue.Place, text);
                break;
            case RvalueKind.Aggregate:
                text.Append("aggregate ").Append(TypeText(module, rvalue.Type)).Append('(');
                for (int i = 0; i < rvalue.Args.Count; i++)
                {
                    if (i > 0)
                    {
                        text.Append(", ");
                    }

                    PrintOperand(module, body, body.Args[rvalue.Args.Start + i], text);
                }

                text.Append(')');
                break;
            case RvalueKind.Len:
                text.Append("len ");
                PrintPlace(module, body, rvalue.Place, text);
                break;
            case RvalueKind.Slice:
                text.Append("slice ");
                PrintPlace(module, body, rvalue.Place, text);
                text.Append(", ");
                PrintOperand(module, body, rvalue.A, text);
                text.Append(", ");
                PrintOperand(module, body, rvalue.B, text);
                break;
            case RvalueKind.Alloca:
                text.Append("alloca ").Append(TypeText(module, rvalue.Type)).Append(", ");
                PrintOperand(module, body, rvalue.A, text);
                text.Append(", ").Append(IrNames.AllocaInit((AllocaInit)rvalue.Aux));
                break;
            case RvalueKind.HasPayload:
                text.Append("haspayload ");
                PrintPlace(module, body, rvalue.Place, text);
                break;
            case RvalueKind.OptionalSome:
                text.Append("optional.some ");
                PrintOperand(module, body, rvalue.A, text);
                break;
            case RvalueKind.OptionalNone:
                text.Append("optional.none ").Append(TypeText(module, rvalue.Type));
                break;
            case RvalueKind.ResultOk:
                text.Append("result.ok ").Append(TypeText(module, rvalue.Type));
                if (!rvalue.A.IsNone)
                {
                    text.Append(' ');
                    PrintOperand(module, body, rvalue.A, text);
                }

                break;
            case RvalueKind.ResultErr:
                text.Append("result.err ").Append(TypeText(module, rvalue.Type)).Append(' ');
                PrintOperand(module, body, rvalue.A, text);
                break;
            case RvalueKind.Err:
                text.Append("err ");
                PrintPlace(module, body, rvalue.Place, text);
                break;
            case RvalueKind.Errcode:
                text.Append("errcode ");
                PrintOperand(module, body, rvalue.A, text);
                break;
            case RvalueKind.Intrinsic:
                text.Append("intrinsic ").Append(module.Strings[rvalue.Aux]).Append('(');
                for (int i = 0; i < rvalue.Args.Count; i++)
                {
                    if (i > 0)
                    {
                        text.Append(", ");
                    }

                    PrintOperand(module, body, body.Args[rvalue.Args.Start + i], text);
                }

                text.Append(')');
                break;
            case RvalueKind.Comptime:
                text.Append("comptime ").Append(Reference(module.Text(module.Functions[rvalue.CalleeId].Key)));
                int[] regionArgs = IrTypes.CallTypeArgs(module, rvalue);
                if (regionArgs.Length > 0)
                {
                    text.Append('<').Append(string.Join(", ", regionArgs.Select(arg => TypeText(module, new TypeId(arg))))).Append('>');
                }

                text.Append('(');
                for (int i = 0; i < rvalue.Args.Count; i++)
                {
                    if (i > 0)
                    {
                        text.Append(", ");
                    }

                    PrintOperand(module, body, body.Args[rvalue.Args.Start + i], text);
                }

                text.Append(')');
                break;
            case RvalueKind.DynMake:
                text.Append("dyn.make ");
                if (rvalue.Callee == CalleeKind.Constrained)
                {
                    ConstrainedRef made = module.ConstrainedRefs[rvalue.Aux];
                    text.Append("param ").Append(module.Text(made.Param)).Append(' ').Append(TypeText(module, made.Interface));
                }
                else
                {
                    text.Append("impl ").Append(Reference(module.Text(module.Impls[rvalue.Aux].Key)));
                }

                text.Append(' ');
                PrintOperand(module, body, rvalue.A, text);
                break;
            case RvalueKind.ClosureMake:
                text.Append("closure.make ").Append(Reference(module.Text(module.Functions[rvalue.CalleeId].Key)));
                int[] closureArgs = IrTypes.CallTypeArgs(module, rvalue);
                if (closureArgs.Length > 0)
                {
                    text.Append('<').Append(string.Join(", ", closureArgs.Select(arg => TypeText(module, new TypeId(arg))))).Append('>');
                }

                text.Append(' ');
                PrintOperand(module, body, rvalue.A, text);
                break;
            case RvalueKind.UnionMake:
                text.Append("union.make ").Append(TypeText(module, rvalue.Type)).Append(' ').Append(rvalue.Aux).Append(' ');
                PrintOperand(module, body, rvalue.A, text);
                break;
            case RvalueKind.Tag:
                text.Append("tag ");
                PrintPlace(module, body, rvalue.Place, text);
                break;
            case RvalueKind.SizeOf:
                text.Append("sizeof ").Append(TypeText(module, rvalue.Type));
                break;
            case RvalueKind.AlignOf:
                text.Append("alignof ").Append(TypeText(module, rvalue.Type));
                break;
            case RvalueKind.OffsetOf:
                text.Append("offsetof ").Append(TypeText(module, rvalue.Type)).Append(' ').Append(rvalue.Aux);
                break;
            default:
                text.Append("call ");
                if (rvalue.Callee == CalleeKind.Direct)
                {
                    text.Append("direct ").Append(Reference(module.Text(module.Functions[rvalue.CalleeId].Key)));
                    int[] typeArgs = IrTypes.CallTypeArgs(module, rvalue);
                    if (typeArgs.Length > 0)
                    {
                        text.Append('<').Append(string.Join(", ", typeArgs.Select(arg => TypeText(module, new TypeId(arg))))).Append('>');
                    }

                }
                else if (rvalue.Callee == CalleeKind.Constrained)
                {
                    ConstrainedRef reference = module.ConstrainedRefs[rvalue.CalleeId];
                    text.Append("constrained param ").Append(module.Text(reference.Param)).Append(' ')
                        .Append(TypeText(module, reference.Interface)).Append(' ').Append(module.Text(reference.Method));
                    if (IrNames.IsOperatorMethod(module.Text(reference.Method)))
                    {
                        text.Append(' ').Append(IrNames.Mode(rvalue.Mode));
                    }

                    int[] constrainedArgs = IrTypes.CallTypeArgs(module, rvalue);
                    if (constrainedArgs.Length > 0)
                    {
                        text.Append('<').Append(string.Join(", ", constrainedArgs.Select(arg => TypeText(module, new TypeId(arg))))).Append('>');
                    }
                }
                else if (rvalue.Callee == CalleeKind.New)
                {
                    text.Append("new ").Append(TypeText(module, rvalue.Type));
                }
                else if (rvalue.Callee == CalleeKind.Closure)
                {
                    text.Append("closure ");
                    PrintOperand(module, body, new OperandId(rvalue.CalleeId), text);
                }
                else if (rvalue.Callee is CalleeKind.Dyn or CalleeKind.Union)
                {
                    text.Append(rvalue.Callee == CalleeKind.Dyn ? "dyn " : "union ");
                    PrintOperand(module, body, new OperandId(rvalue.CalleeId), text);
                    text.Append(' ').Append(rvalue.Aux);
                }
                else
                {
                    text.Append("indirect ");
                    PrintOperand(module, body, new OperandId(rvalue.CalleeId), text);
                }

                text.Append('(');
                for (int i = 0; i < rvalue.Args.Count; i++)
                {
                    if (i > 0)
                    {
                        text.Append(", ");
                    }

                    PrintOperand(module, body, body.Args[rvalue.Args.Start + i], text);
                }

                text.Append(')');
                break;
        }
    }
}
