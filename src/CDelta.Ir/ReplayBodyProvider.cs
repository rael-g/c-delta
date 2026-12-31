using System.Collections.Immutable;
using CDelta.Diagnostics;

namespace CDelta.Ir;

/// <summary>Answers the requests of a record in its order, growing the module of the record; any other request throws.</summary>
public sealed class ReplayBodyProvider(ProviderRecord record, DiagnosticBag diagnostics) : IBodyProvider
{
    private int _next;

    public bool Finished => _next == record.Exchanges.Count;

    public Body? Lower(FunctionId function) => Answer(RequestKind.Lower, function.Index).Body;

    public ImmutableArray<FunctionId> Methods(StructId structure) => Functions(RequestKind.StructMethods, structure.Index);

    public ImmutableArray<FunctionId> Methods(InterfaceId contract) => Functions(RequestKind.InterfaceMethods, contract.Index);

    public ImmutableArray<TypeId> Interfaces(StructId structure) =>
        [.. Answer(RequestKind.Interfaces, structure.Index).Ids.Select(id => new TypeId(id))];

    public ImmutableArray<FunctionId> GenericMethods(StructId structure) => Functions(RequestKind.StructGenericMethods, structure.Index);

    public ImmutableArray<FunctionId> Constructors(StructId structure) => Functions(RequestKind.Constructors, structure.Index);

    public ImmutableArray<FunctionId> GenericMethods(InterfaceId contract) => Functions(RequestKind.InterfaceGenericMethods, contract.Index);

    public ImmutableArray<int> Properties(StructId structure) => [.. Answer(RequestKind.StructProperties, structure.Index).Ids];

    public ImmutableArray<int> Properties(InterfaceId contract) => [.. Answer(RequestKind.InterfaceProperties, contract.Index).Ids];

    public ImmutableArray<int> FieldVisibility(StructId structure) => [.. Answer(RequestKind.FieldVisibility, structure.Index).Ids];

    public MemberVisibility Visibility(FunctionId function) => (MemberVisibility)Answer(RequestKind.FunctionVisibility, function.Index).Ids[0];

    public bool HasErrors(FunctionId function) => Answer(RequestKind.HasErrors, function.Index).HasErrors;

    public ImmutableArray<Reference> References(StructId structure) => Uses(RequestKind.StructReferences, structure.Index);

    public ImmutableArray<Reference> References(EnumId enumeration) => Uses(RequestKind.EnumReferences, enumeration.Index);

    public ImmutableArray<Reference> References(UnionId union) => Uses(RequestKind.UnionReferences, union.Index);

    public ImmutableArray<Reference> References(InterfaceId contract) => Uses(RequestKind.InterfaceReferences, contract.Index);

    public ImmutableArray<Reference> References(FunctionId function) => Uses(RequestKind.FunctionReferences, function.Index);

    private ImmutableArray<FunctionId> Functions(RequestKind kind, int declaration) =>
        [.. Answer(kind, declaration).Ids.Select(id => new FunctionId(id))];

    private ImmutableArray<Reference> Uses(RequestKind kind, int declaration) => [.. Answer(kind, declaration).References];

    private ProviderResponse Answer(RequestKind kind, int declaration)
    {
        var asked = new ProviderRequest(kind, declaration);
        if (Finished || record.Exchanges[_next].Request != asked)
        {
            string expected = Finished ? "no further request" : record.Exchanges[_next].Request.ToString();
            throw new InvalidOperationException($"request {_next} of the replay is {asked}, the record has {expected}");
        }

        ProviderResponse response = record.Exchanges[_next++].Response;
        ModuleAdditions.Apply(record.Module, response.Additions);
        foreach (ProviderDiagnostic reported in response.Diagnostics)
        {
            diagnostics.Add(new Diagnostic(Enum.Parse<DiagnosticCode>(reported.Code), reported.Location, reported.Notes, reported.Construct));
        }

        return response;
    }
}
