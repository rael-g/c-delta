using System.Collections.Immutable;
using CDelta.Ir;
using Microsoft.CodeAnalysis;

namespace CDelta.Frontend.CSharp;

public sealed partial class CSharpFrontend
{
    private const string PropertyKeySuffix = "/property";

    private readonly Dictionary<IPropertySymbol, FunctionId> _properties = new(SymbolEqualityComparer.Default);

    public ImmutableArray<int> Properties(StructId structure) => PropertiesOf(_types.SymbolOf(structure));

    public ImmutableArray<int> Properties(InterfaceId contract) => PropertiesOf(_types.SymbolOf(contract));

    public ImmutableArray<int> FieldVisibility(StructId structure) =>
        _types.SymbolOf(structure) is { } type ? [.. _types.FieldVisibilities(type).Select(visibility => (int)visibility)] : [];

    public MemberVisibility Visibility(FunctionId function) =>
        function.Index < _symbols.Count && _symbols[function.Index] is { } member
            ? TypeMapper.VisibilityOf(member.DeclaredAccessibility)
            : MemberVisibility.Public;

    private ImmutableArray<int> PropertiesOf(INamedTypeSymbol? type)
    {
        if (type is null || !type.Locations.Any(location => location.IsInSource))
        {
            return [];
        }

        var listed = new List<int>();
        foreach (IPropertySymbol property in type.GetMembers().OfType<IPropertySymbol>())
        {
            if (property.IsIndexer || !property.Locations.Any(location => location.IsInSource))
            {
                continue;
            }

            listed.Add(DescriptorOf(type, property).Index);
            listed.Add((int)TypeMapper.VisibilityOf(property.DeclaredAccessibility)
                | (property.GetMethod is null ? 0 : PropertyFlags.Getter)
                | (property.SetMethod is null ? 0 : PropertyFlags.Setter));
        }

        return [.. listed];
    }

    /// <summary>A function without a body that carries the name, type and attributes of a property.</summary>
    private FunctionId DescriptorOf(INamedTypeSymbol type, IPropertySymbol property)
    {
        if (_properties.TryGetValue(property.OriginalDefinition, out FunctionId existing))
        {
            return existing;
        }

        IPropertySymbol declared = property.OriginalDefinition;
        Location location = declared.Locations.FirstOrDefault() ?? Location.None;
        Module module = Module;
        ParamDecl[] receiver = declared.IsStatic
            ? []
            : [new ParamDecl(module.Intern("this"), Builder.Pointer(Builder.Primitive(CDelta.Ir.TypeKind.Void), TypeFlags.None), ParamMode.Ref)];
        TypeId result = _types.ReferenceType(_types.Map(declared.Type, location), declared.RefKind);
        string name = declared.ContainingType.ToDisplayString(_typeFormat) + "." + declared.Name;
        FunctionId id = Builder.DeclareFunction(
            KeyFor(declared.ContainingType) + "." + declared.MetadataName + PropertyKeySuffix,
            name,
            SpanOf(location),
            Origin.FromSource(module.Intern(Language)),
            receiver,
            false,
            result,
            CallConv.Default,
            LinkageKind.Internal,
            null,
            [],
            TypeMapper.ModeOf(declared.RefKind));
        Builder.SetTypeParams(id, [.. TypeMapper.AllTypeParameters(declared.ContainingType).Select(parameter => parameter.Name)]);
        _properties.Add(declared, id);
        ReserveSymbol();
        module.Functions[id.Index] = module.Functions[id.Index] with { Attributes = Builder.ExtendAttributes(module.Functions[id.Index].Attributes, _types.AttributesOf(declared)) };
        return id;
    }
}
