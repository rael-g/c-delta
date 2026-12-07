using CDelta.Ir;
using Microsoft.CodeAnalysis;
using TypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.CSharp;

internal sealed partial class TypeMapper
{
    private const string AttributePrefix = "cs.";
    private const string CorelibAssembly = "CDelta.Corelib";

    private readonly Dictionary<INamedTypeSymbol, StructId> _attributeStructs = new(SymbolEqualityComparer.Default);

    public List<(string Name, TypeId Type, IReadOnlyList<(string? Name, ConstId Value)> Arguments)> AttributesOf(ISymbol symbol)
    {
        var listed = new List<(string Name, TypeId Type, IReadOnlyList<(string? Name, ConstId Value)> Arguments)>();
        foreach (AttributeData attribute in symbol.GetAttributes())
        {
            if (attribute.AttributeClass is not { TypeKind: not Microsoft.CodeAnalysis.TypeKind.Error } declared
                || declared.ContainingAssembly.Name == CorelibAssembly)
            {
                continue;
            }

            Location location = attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? Location.None;
            var arguments = new List<(string? Name, ConstId Value)>();
            arguments.AddRange(attribute.ConstructorArguments.Select(argument => ((string?)null, AttributeConstant(argument, location))));
            arguments.AddRange(attribute.NamedArguments.Select(argument => ((string?)argument.Key, AttributeConstant(argument.Value, location))));
            listed.Add((AttributePrefix + declared.OriginalDefinition.ToDisplayString(_nameFormat), AttributeType(declared, location), arguments));
        }

        return listed;
    }

    public TypeId AttributeClass(INamedTypeSymbol type, Location location) =>
        type.IsUnboundGenericType ? builder.StructType(FieldlessOf(type.OriginalDefinition)) : AttributeType(type, location);

    private TypeId AttributeType(INamedTypeSymbol type, Location location)
    {
        StructId id = FieldlessOf(type.OriginalDefinition);
        return builder.StructType(id, [.. type.TypeArguments.Select(argument => Map(argument, location))]);
    }

    private StructId FieldlessOf(INamedTypeSymbol definition)
    {
        if (_attributeStructs.TryGetValue(definition, out StructId existing))
        {
            return existing;
        }

        Module module = builder.Module;
        StructId id = builder.BeginStruct(
            KeyFor(definition),
            definition.ToDisplayString(_nameFormat),
            spanOf(definition.Locations.FirstOrDefault(item => item.IsInSource) ?? Location.None),
            Origin.FromSource(module.Intern(Language)),
            StructLayoutKind.C,
            0,
            0,
            []);
        _attributeStructs.Add(definition, id);
        builder.SetStructTypeParams(id, [.. definition.TypeParameters.Select(parameter => parameter.Name)]);
        builder.DefineFields(id, []);
        module.Structs[id.Index] = module.Structs[id.Index] with { Namespace = NamespaceOf(definition), Partial = IsPartial(definition) };
        if (definition.IsStatic)
        {
            _structs.Add(definition, id);
        }

        module.Structs[id.Index] = module.Structs[id.Index] with { Declaring = DeclaringOf(definition, false) };

        return id;
    }

    private ConstId AttributeConstant(TypedConstant argument, Location location)
    {
        if (argument.Type is null)
        {
            throw new UnsupportedConstructException("this attribute argument is not supported yet", location);
        }

        if (argument.Kind == TypedConstantKind.Array)
        {
            TypeId element = AttributeValueType(((IArrayTypeSymbol)argument.Type).ElementType, location);
            ConstId[] items = argument.IsNull ? [] : [.. argument.Values.Select(item => AttributeConstant(item, location))];
            return builder.AggregateConstant(builder.ArrayOf(element, items.Length), items);
        }

        if (argument.Kind == TypedConstantKind.Type)
        {
            return argument.Value is ITypeSymbol described
                ? builder.TypeConstant(Map(described, location))
                : throw new UnsupportedConstructException("a null type argument of an attribute is not supported yet", location);
        }

        if (argument.Type.SpecialType == SpecialType.System_String)
        {
            return builder.TextConstant((string?)argument.Value ?? string.Empty);
        }

        TypeId type = AttributeValueType(argument.Type, location);
        return argument.Value switch
        {
            bool flag => builder.BoolConstant(type, flag),
            float single => builder.FloatConstant(type, BitConverter.SingleToUInt32Bits(single)),
            double number => builder.FloatConstant(type, BitConverter.DoubleToUInt64Bits(number)),
            char symbol => builder.IntConstant(type, symbol),
            { } integer => builder.IntConstant(type, ToInt128(integer)),
            null => throw new UnsupportedConstructException("a null argument of this type is not supported yet in an attribute", location),
        };
    }

    private TypeId AttributeValueType(ITypeSymbol type, Location location)
    {
        if (type.SpecialType == SpecialType.System_String)
        {
            return builder.SliceOf(builder.Primitive(TypeKind.U8), true);
        }

        return type.ToDisplayString() == "System.Type" ? builder.Primitive(TypeKind.ComptimeType) : Map(type, location);
    }
}
