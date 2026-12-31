using System.Collections.Immutable;

namespace CDelta.Ir;

public interface IBodyProvider
{
    Body? Lower(FunctionId function);

    ImmutableArray<FunctionId> Methods(StructId structure);

    ImmutableArray<FunctionId> Methods(InterfaceId contract) => [];

    ImmutableArray<TypeId> Interfaces(StructId structure) => [];

    ImmutableArray<FunctionId> GenericMethods(StructId structure) => [];

    ImmutableArray<FunctionId> Constructors(StructId structure) => [];

    ImmutableArray<FunctionId> GenericMethods(InterfaceId contract) => [];

    /// <summary>For each declared property, the function that describes it and then its <see cref="PropertyFlags"/>.</summary>
    ImmutableArray<int> Properties(StructId structure) => [];

    ImmutableArray<int> Properties(InterfaceId contract) => [];

    /// <summary>The <see cref="MemberVisibility"/> of each field, in the order of the struct's fields.</summary>
    ImmutableArray<int> FieldVisibility(StructId structure) => [];

    MemberVisibility Visibility(FunctionId function) => MemberVisibility.Public;

    bool HasErrors(FunctionId function) => false;

    ImmutableArray<Reference> References(StructId structure) => [];

    ImmutableArray<Reference> References(EnumId enumeration) => [];

    ImmutableArray<Reference> References(UnionId union) => [];

    ImmutableArray<Reference> References(InterfaceId contract) => [];

    ImmutableArray<Reference> References(FunctionId function) => [];
}
