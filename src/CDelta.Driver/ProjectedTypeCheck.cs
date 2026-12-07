using System.Globalization;
using CDelta.Core;
using CDelta.Diagnostics;
using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Driver;

internal readonly record struct ProjectedTypeUse(string Key, ProjectedType Named);

internal static class ProjectedTypeCheck
{
    public static bool Run(Module module, IReadOnlyDictionary<string, Module> imported, Target target, IReadOnlyList<ProjectedTypeUse> uses, DiagnosticBag diagnostics)
    {
        var layouts = new TypeLayouts(module, target);
        foreach (ProjectedTypeUse use in uses)
        {
            Module? source = imported.Values.FirstOrDefault(candidate => candidate.StructsByKey.ContainsKey(use.Key));
            string? difference = source is null ? "the struct " + use.Key + " is not imported" : Compare(module, layouts, source, new TypeLayouts(source, target), use);
            if (difference is not null)
            {
                diagnostics.Add(DiagnosticCode.CD6018, new Location(use.Named.Path, use.Named.Line, 1), new Note(null, difference));
                return false;
            }
        }

        return true;
    }

    private static string? Compare(Module module, TypeLayouts layouts, Module source, TypeLayouts sourceLayouts, ProjectedTypeUse use)
    {
        StructId raw = source.StructsByKey[use.Key];

        if (!module.StructsByKey.TryGetValue(use.Named.Type, out StructId named))
        {
            return "the type " + use.Named.Type + " is not a struct of the program";
        }

        TypeSizes rawSizes = sourceLayouts.OfStruct(raw);
        TypeSizes namedSizes = layouts.OfStruct(named);
        string label = use.Named.Type + " and " + use.Key;
        if (rawSizes.Size != namedSizes.Size)
        {
            return label + " differ in size: " + namedSizes.Size.ToString(CultureInfo.InvariantCulture) + " and " + rawSizes.Size.ToString(CultureInfo.InvariantCulture);
        }

        if (rawSizes.Alignment != namedSizes.Alignment)
        {
            return label + " differ in alignment: " + namedSizes.Alignment.ToString(CultureInfo.InvariantCulture) + " and " + rawSizes.Alignment.ToString(CultureInfo.InvariantCulture);
        }

        IdRange rawFields = source.Structs[raw.Index].Fields;
        IdRange namedFields = module.Structs[named.Index].Fields;
        if (rawFields.Count != namedFields.Count)
        {
            return label + " differ in the number of fields: " + namedFields.Count.ToString(CultureInfo.InvariantCulture) + " and " + rawFields.Count.ToString(CultureInfo.InvariantCulture);
        }

        for (int i = 0; i < rawFields.Count; i++)
        {
            FieldDecl rawField = source.Fields[rawFields.Start + i];
            FieldDecl namedField = module.Fields[namedFields.Start + i];
            string position = "field " + i.ToString(CultureInfo.InvariantCulture) + " of " + label;
            if (rawField.Offset != namedField.Offset)
            {
                return position + " differ in offset: " + namedField.Offset.ToString(CultureInfo.InvariantCulture) + " and " + rawField.Offset.ToString(CultureInfo.InvariantCulture);
            }

            string rawShape = Shape(source, sourceLayouts, rawField.Type);
            string namedShape = Shape(module, layouts, namedField.Type);
            if (rawShape != namedShape)
            {
                return position + " differ in type: " + namedShape + " and " + rawShape;
            }
        }

        return null;
    }

    private static string Shape(Module module, TypeLayouts layouts, TypeId type)
    {
        TypeNode node = module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Ptr or TypeKind.Fn:
                return "pointer";
            case TypeKind.Array:
                return Shape(module, layouts, new TypeId(node.A)) + "[" + node.B.ToString(CultureInfo.InvariantCulture) + "]";
            case TypeKind.Struct:
                layouts.OfStruct(new StructId(node.A));
                IdRange fields = module.Structs[node.A].Fields;
                var parts = new List<string>();
                for (int i = 0; i < fields.Count; i++)
                {
                    FieldDecl field = module.Fields[fields.Start + i];
                    parts.Add(field.Offset.ToString(CultureInfo.InvariantCulture) + ":" + Shape(module, layouts, field.Type));
                }

                return "{" + string.Join(",", parts) + "}";
            default:
                TypeSizes sizes = layouts.Of(type);
                string family = IrTypes.IsFloat(node.Kind) ? "float" : IrTypes.IsInteger(node.Kind) ? (IsSigned(node.Kind) ? "signed" : "unsigned") : node.Kind.ToString();
                return family + sizes.Size.ToString(CultureInfo.InvariantCulture);
        }
    }

    private static bool IsSigned(TypeKind kind) => kind is TypeKind.I8 or TypeKind.I16 or TypeKind.I32 or TypeKind.I64 or TypeKind.ISize
        or TypeKind.CSChar or TypeKind.CShort or TypeKind.CInt or TypeKind.CLong or TypeKind.CLongLong;
}
