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

    bool HasErrors(FunctionId function) => false;

    ImmutableArray<Reference> References(StructId structure) => [];

    ImmutableArray<Reference> References(EnumId enumeration) => [];

    ImmutableArray<Reference> References(UnionId union) => [];

    ImmutableArray<Reference> References(InterfaceId contract) => [];

    ImmutableArray<Reference> References(FunctionId function) => [];
}
