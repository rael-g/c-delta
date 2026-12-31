using System.Collections.Immutable;
using CDelta.Ir;

namespace CDelta.Driver;

internal sealed class CachingBodyProvider(IBodyProvider inner, ModuleBuilder builder) : IBodyProvider
{
    public ImmutableArray<FunctionId> Methods(StructId structure) => inner.Methods(structure);

    public ImmutableArray<FunctionId> Methods(InterfaceId contract) => inner.Methods(contract);

    public ImmutableArray<TypeId> Interfaces(StructId structure) => inner.Interfaces(structure);

    public ImmutableArray<FunctionId> GenericMethods(StructId structure) => inner.GenericMethods(structure);

    public ImmutableArray<FunctionId> Constructors(StructId structure) => inner.Constructors(structure);

    public ImmutableArray<FunctionId> GenericMethods(InterfaceId contract) => inner.GenericMethods(contract);

    public Body? Lower(FunctionId function)
    {
        if (function.Index < builder.Module.Bodies.Count && builder.Module.Bodies[function.Index] is { } lowered)
        {
            return lowered;
        }

        Body? body = inner.Lower(function);
        if (body is not null)
        {
            builder.SetBody(function, body);
        }

        return body;
    }

    public ImmutableArray<int> Properties(StructId structure) => inner.Properties(structure);

    public ImmutableArray<int> Properties(InterfaceId contract) => inner.Properties(contract);

    public ImmutableArray<int> FieldVisibility(StructId structure) => inner.FieldVisibility(structure);

    public MemberVisibility Visibility(FunctionId function) => inner.Visibility(function);

    public bool HasErrors(FunctionId function) => inner.HasErrors(function);

    public ImmutableArray<Reference> References(StructId structure) => inner.References(structure);

    public ImmutableArray<Reference> References(EnumId enumeration) => inner.References(enumeration);

    public ImmutableArray<Reference> References(UnionId union) => inner.References(union);

    public ImmutableArray<Reference> References(InterfaceId contract) => inner.References(contract);

    public ImmutableArray<Reference> References(FunctionId function) => inner.References(function);
}
