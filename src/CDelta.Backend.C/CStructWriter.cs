using System.Text;
using System.Text.RegularExpressions;
using CDelta.Ir;

namespace CDelta.Backend.C;

internal sealed partial class CStructWriter(Module module, CNames names)
{
    private const string Indent = "    ";
    private const string PaddingPrefix = "cd_pad";
    private const string MinimumSizeField = "cd_min";
    private const string AlignmentField = "cd_align";
    private const string EmptyField = "uint8_t cd_empty";

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex Identifier();

    public List<(int ArrayType, int Struct)> TypeOrder(List<StructId> structs)
    {
        var order = new List<(int ArrayType, int Struct)>();
        var visitedStructs = new HashSet<int>();
        var visitedTypes = new HashSet<int>();
        HashSet<int> attributes = IrTypes.AttributeStructs(module);
        foreach (StructId id in structs)
        {
            VisitStruct(id, visitedStructs, visitedTypes, order);
        }

        for (int i = 0; i < module.Types.Count; i++)
        {
            if (IsAggregateType(module.Types[i]) && !IsAttributeStruct(module.Types[i], attributes) && !IrTypes.ContainsComptimeOnly(module, new TypeId(i)))
            {
                VisitType(new TypeId(i), visitedStructs, visitedTypes, order);
            }
        }

        return order;
    }

    private static bool IsAttributeStruct(TypeNode node, HashSet<int> attributes) =>
        node.Kind == TypeKind.Struct && attributes.Contains(node.A);

    public string ForwardDeclarations(List<StructId> order)
    {
        var text = new StringBuilder();
        foreach (StructId id in order)
        {
            if (CNames.IsImported(module, module.Structs[id.Index].Origin))
            {
                continue;
            }

            string name = names.Struct(id);
            text.Append("typedef struct ").Append(name).Append(' ').Append(name).Append(";\n");
        }

        return text.ToString();
    }

    public List<StructId> DependencyOrder()
    {
        HashSet<int> attributes = IrTypes.AttributeStructs(module);
        return [.. IrPrinter.OrderedStructs(module).Where(id => !attributes.Contains(id.Index) && !IrTypes.ContainsComptimeOnly(module, new ModuleBuilder(module).StructType(id)))];
    }

    public string Definitions(List<(int ArrayType, int Struct)> order, Func<StructId, string?>? guardOf = null, IReadOnlySet<string>? declared = null)
    {
        var text = new StringBuilder();
        var defined = new HashSet<string>();
        foreach ((int arrayType, int structIndex) in order)
        {
            if (arrayType >= 0)
            {
                TypeNode node = module.Types[arrayType];
                if (node.Kind == TypeKind.Result && IsVoid(new TypeId(node.A)))
                {
                    continue;
                }

                string definition = node.Kind switch
                {
                    TypeKind.Optional => CTypes.OptionalDefinition(module, names, node, IsDeclared(node, declared)),
                    TypeKind.Result => CTypes.ResultDefinition(module, names, node, IsDeclared(node, declared)),
                    TypeKind.Union => CTypes.UnionDefinition(module, names, node),
                    _ => CTypes.ArrayDefinition(module, names, node, IsDeclared(node, declared)),
                };
                if (defined.Add(definition))
                {
                    text.Append(definition);
                }
            }
            else if (!CNames.IsImported(module, module.Structs[structIndex].Origin))
            {
                var id = new StructId(structIndex);
                string definition = Definition(id, guardOf is not null) + "\n";
                text.Append(guardOf?.Invoke(id) is { } guard ? CHeaderWriter.Guarded(guard, definition + Assertions([id])) : definition);
            }
        }

        return text.ToString();
    }

    private bool IsDeclared(TypeNode node, IReadOnlySet<string>? declared) =>
        declared?.Contains(CTypes.Spell(module, names, module.Type(node))) == true;

    public string Assertions(List<StructId> order)
    {
        var text = new StringBuilder();
        foreach (StructId id in order)
        {
            StructDecl declaration = module.Structs[id.Index];
            if (declaration.Origin.Kind == OriginKind.CHeader && !CNames.IsImported(module, declaration.Origin))
            {
                continue;
            }

            string name = names.Struct(id);
            string display = module.Text(declaration.Name).Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
            text.Append("_Static_assert(sizeof(").Append(name).Append(") == ").Append(declaration.Size)
                .Append(", \"layout of ").Append(display).Append("\");\n");
            text.Append("_Static_assert(_Alignof(").Append(name).Append(") == ").Append(declaration.Alignment)
                .Append(", \"layout of ").Append(display).Append("\");\n");
            string[] fieldNames = FieldNames(module, declaration);
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                FieldDecl field = module.Fields[declaration.Fields.Start + i];
                if (field.BitWidth != FieldDecl.NoBits || IsVoid(field.Type))
                {
                    continue;
                }

                text.Append("_Static_assert(offsetof(").Append(name).Append(", ").Append(fieldNames[i]).Append(") == ")
                    .Append(field.Offset).Append(", \"layout of ").Append(display).Append('.')
                    .Append(module.Text(field.Name)).Append("\");\n");
            }
        }

        return text.ToString();
    }

    private void VisitStruct(StructId id, HashSet<int> visitedStructs, HashSet<int> visitedTypes, List<(int ArrayType, int Struct)> order)
    {
        if (!visitedStructs.Add(id.Index))
        {
            return;
        }

        StructDecl declaration = module.Structs[id.Index];
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            VisitType(module.Fields[declaration.Fields.Start + i].Type, visitedStructs, visitedTypes, order);
        }

        order.Add((-1, id.Index));
    }

    private void VisitType(TypeId type, HashSet<int> visitedStructs, HashSet<int> visitedTypes, List<(int ArrayType, int Struct)> order)
    {
        TypeNode node = module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Struct:
                VisitStruct(new StructId(node.A), visitedStructs, visitedTypes, order);
                break;
            case TypeKind.Array when node.B == 0:
                break;
            case TypeKind.Array:
            case TypeKind.Optional:
            case TypeKind.Result:
                if (visitedTypes.Add(type.Index))
                {
                    VisitType(new TypeId(node.A), visitedStructs, visitedTypes, order);
                    order.Add((type.Index, -1));
                }

                break;
            case TypeKind.Union:
                if (visitedTypes.Add(type.Index))
                {
                    UnionDecl union = module.Unions[node.A];
                    for (int i = 0; i < union.Members.Count; i++)
                    {
                        VisitType(module.UnionMembers[union.Members.Start + i], visitedStructs, visitedTypes, order);
                    }

                    order.Add((type.Index, -1));
                }

                break;
        }
    }

    private static bool IsAggregateType(TypeNode node) =>
        node.Kind is TypeKind.Array or TypeKind.Optional or TypeKind.Result or TypeKind.Union;

    private int NaturalAlignment(StructDecl declaration)
    {
        int alignment = 1;
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = module.Fields[declaration.Fields.Start + i];
            if (IsVoid(field.Type))
            {
                continue;
            }

            int natural = CLayout.AlignmentOf(module, field.Type);
            if (declaration.Layout == StructLayoutKind.Packed)
            {
                natural = Math.Min(natural, declaration.Pack);
            }

            alignment = Math.Max(alignment, Math.Max(natural, field.BitWidth == FieldDecl.NoBits ? field.Align : 0));
        }

        return alignment;
    }

    private bool IsVoid(TypeId type) => module.Types[type.Index].Kind == TypeKind.Void;

    public static string[] FieldNames(Module module, StructDecl declaration)
    {
        string[] result = new string[declaration.Fields.Count];
        var used = new HashSet<string>();
        for (int i = 0; i < result.Length; i++)
        {
            string candidate = module.Text(module.Fields[declaration.Fields.Start + i].Name);
            bool valid = Identifier().IsMatch(candidate) && !CKeywords.IsReserved(candidate)
                && !candidate.StartsWith(PaddingPrefix, StringComparison.Ordinal)
                && !candidate.StartsWith(MinimumSizeField, StringComparison.Ordinal)
                && !candidate.StartsWith(AlignmentField, StringComparison.Ordinal)
                && !used.Contains(candidate);
            result[i] = valid ? candidate : "f" + i;
            used.Add(result[i]);
        }

        return result;
    }

    private string FieldText(FieldDecl field, string name, bool spelledInFull)
    {
        string aligned = field.BitWidth == FieldDecl.NoBits && field.Align > 0 && field.Align > CLayout.AlignmentOf(module, field.Type)
            ? "_Alignas(" + field.Align + ") "
            : string.Empty;
        string declaration = aligned + (spelledInFull
            ? CHeaderWriter.Declare(module, names, field.Type, name)
            : CTypes.Spell(module, names, field.Type) + " " + name);
        return field.BitWidth != FieldDecl.NoBits ? declaration + " : " + field.BitWidth : declaration;
    }

    private string Definition(StructId id, bool spelledInFull)
    {
        StructDecl declaration = module.Structs[id.Index];
        string[] fieldNames = FieldNames(module, declaration);
        var order = new List<int>();
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            if (!IsVoid(module.Fields[declaration.Fields.Start + i].Type))
            {
                order.Add(i);
            }
        }

        order.Sort((a, b) =>
        {
            int byOffset = module.Fields[declaration.Fields.Start + a].Offset.CompareTo(module.Fields[declaration.Fields.Start + b].Offset);
            return byOffset != 0 ? byOffset : a.CompareTo(b);
        });

        var body = new StringBuilder();
        bool alignMarker = declaration.MinAlign > 0 && declaration.MinAlign > NaturalAlignment(declaration);
        string inner = declaration.MinSize > 0 || alignMarker ? Indent + Indent : Indent;
        if (order.Count == 0)
        {
            body.Append(inner).Append(EmptyField).Append(";\n");
        }
        else if (declaration.Layout == StructLayoutKind.Explicit)
        {
            body.Append(inner).Append("union\n").Append(inner).Append("{\n");
            foreach (int i in order)
            {
                FieldDecl field = module.Fields[declaration.Fields.Start + i];
                bool misaligned = field.Offset % CLayout.AlignmentOf(module, field.Type) != 0;
                body.Append(inner).Append(Indent).Append(misaligned ? "struct __attribute__((packed)) { " : "struct { ");
                if (field.Offset > 0)
                {
                    body.Append("uint8_t ").Append(PaddingPrefix).Append(i).Append('[').Append(field.Offset).Append("]; ");
                }

                body.Append(FieldText(field, fieldNames[i], spelledInFull)).Append("; };\n");
            }

            body.Append(inner).Append(Indent).Append("_Alignas(").Append(declaration.Alignment).Append(") uint8_t ").Append(AlignmentField).Append(";\n");
            body.Append(inner).Append("};\n");
        }
        else
        {
            foreach (int i in order)
            {
                body.Append(inner).Append(FieldText(module.Fields[declaration.Fields.Start + i], fieldNames[i], spelledInFull)).Append(";\n");
            }
        }

        string name = names.Struct(id);
        var text = new StringBuilder();
        bool packed = declaration.Layout == StructLayoutKind.Packed;
        if (packed)
        {
            text.Append("#pragma pack(push, ").Append(declaration.Pack).Append(")\n");
        }

        text.Append("struct ").Append(name).Append('\n').Append("{\n");
        if (declaration.MinSize > 0 || alignMarker)
        {
            text.Append(Indent).Append("union\n").Append(Indent).Append("{\n").Append(Indent).Append(Indent).Append("struct\n")
                .Append(Indent).Append(Indent).Append("{\n").Append(Indent).Append(body).Append(Indent).Append(Indent).Append("};\n");
            if (declaration.MinSize > 0)
            {
                text.Append(Indent).Append(Indent).Append("uint8_t ").Append(MinimumSizeField).Append('[').Append(declaration.MinSize).Append("];\n");
            }

            if (alignMarker)
            {
                text.Append(Indent).Append(Indent).Append("_Alignas(").Append(declaration.MinAlign).Append(") uint8_t ").Append(AlignmentField).Append(";\n");
            }

            text.Append(Indent).Append("};\n");
        }
        else
        {
            text.Append(body);
        }

        text.Append("};\n");
        if (packed)
        {
            text.Append("#pragma pack(pop)\n");
        }

        return text.ToString();
    }
}
