using System.Collections.Immutable;

namespace CDelta.Ir;

public interface IBodyProvider
{
    Body? Lower(FunctionId function);

    ImmutableArray<FunctionId> Methods(StructId structure);
}
