using System.Collections.Immutable;
using CDelta.Diagnostics;

namespace CDelta.Ir;

/// <summary>Answers from another provider and records each request and its answer; <c>module</c> and <c>diagnostics</c> must be the ones that provider writes to.</summary>
public sealed class RecordingBodyProvider : IBodyProvider
{
    private readonly IBodyProvider _inner;
    private readonly Module _module;
    private readonly DiagnosticBag _diagnostics;
    private readonly List<byte> _record = [];

    public RecordingBodyProvider(IBodyProvider inner, Module module, DiagnosticBag diagnostics, RecordedFacts facts)
    {
        _inner = inner;
        _module = module;
        _diagnostics = diagnostics;
        ProviderRecordWriter.Entry(_record, ProviderRecordWriter.Facts(facts));
        ProviderRecordWriter.Entry(_record, IrBinaryWriter.Write(module));
    }

    public byte[] Record() => [.. _record];

    public Body? Lower(FunctionId function) =>
        Ask(RequestKind.Lower, function.Index, () => _inner.Lower(function), (additions, body, reported) =>
            new ProviderResponse { Kind = RequestKind.Lower, Additions = additions, Body = body, Diagnostics = reported });

    public ImmutableArray<FunctionId> Methods(StructId structure) =>
        Functions(RequestKind.StructMethods, structure.Index, () => _inner.Methods(structure));

    public ImmutableArray<FunctionId> Methods(InterfaceId contract) =>
        Functions(RequestKind.InterfaceMethods, contract.Index, () => _inner.Methods(contract));

    public ImmutableArray<TypeId> Interfaces(StructId structure) =>
        Ask(RequestKind.Interfaces, structure.Index, () => _inner.Interfaces(structure), (additions, types, reported) =>
            new ProviderResponse { Kind = RequestKind.Interfaces, Additions = additions, Ids = [.. types.Select(type => type.Index)], Diagnostics = reported });

    public ImmutableArray<FunctionId> GenericMethods(StructId structure) =>
        Functions(RequestKind.StructGenericMethods, structure.Index, () => _inner.GenericMethods(structure));

    public ImmutableArray<FunctionId> Constructors(StructId structure) =>
        Functions(RequestKind.Constructors, structure.Index, () => _inner.Constructors(structure));

    public ImmutableArray<FunctionId> GenericMethods(InterfaceId contract) =>
        Functions(RequestKind.InterfaceGenericMethods, contract.Index, () => _inner.GenericMethods(contract));

    public ImmutableArray<int> Properties(StructId structure) =>
        Numbers(RequestKind.StructProperties, structure.Index, () => _inner.Properties(structure));

    public ImmutableArray<int> Properties(InterfaceId contract) =>
        Numbers(RequestKind.InterfaceProperties, contract.Index, () => _inner.Properties(contract));

    public ImmutableArray<int> FieldVisibility(StructId structure) =>
        Numbers(RequestKind.FieldVisibility, structure.Index, () => _inner.FieldVisibility(structure));

    public MemberVisibility Visibility(FunctionId function) =>
        (MemberVisibility)Numbers(RequestKind.FunctionVisibility, function.Index, () => [(int)_inner.Visibility(function)])[0];

    public bool HasErrors(FunctionId function) =>
        Ask(RequestKind.HasErrors, function.Index, () => _inner.HasErrors(function), (additions, found, reported) =>
            new ProviderResponse { Kind = RequestKind.HasErrors, Additions = additions, HasErrors = found, Diagnostics = reported });

    public ImmutableArray<Reference> References(StructId structure) =>
        Uses(RequestKind.StructReferences, structure.Index, () => _inner.References(structure));

    public ImmutableArray<Reference> References(EnumId enumeration) =>
        Uses(RequestKind.EnumReferences, enumeration.Index, () => _inner.References(enumeration));

    public ImmutableArray<Reference> References(UnionId union) =>
        Uses(RequestKind.UnionReferences, union.Index, () => _inner.References(union));

    public ImmutableArray<Reference> References(InterfaceId contract) =>
        Uses(RequestKind.InterfaceReferences, contract.Index, () => _inner.References(contract));

    public ImmutableArray<Reference> References(FunctionId function) =>
        Uses(RequestKind.FunctionReferences, function.Index, () => _inner.References(function));

    private ImmutableArray<FunctionId> Functions(RequestKind kind, int declaration, Func<ImmutableArray<FunctionId>> ask) =>
        Ask(kind, declaration, ask, (additions, functions, reported) =>
            new ProviderResponse { Kind = kind, Additions = additions, Ids = [.. functions.Select(function => function.Index)], Diagnostics = reported });

    private ImmutableArray<int> Numbers(RequestKind kind, int declaration, Func<ImmutableArray<int>> ask) =>
        Ask(kind, declaration, ask, (additions, numbers, reported) =>
            new ProviderResponse { Kind = kind, Additions = additions, Ids = numbers, Diagnostics = reported });

    private ImmutableArray<Reference> Uses(RequestKind kind, int declaration, Func<ImmutableArray<Reference>> ask) =>
        Ask(kind, declaration, ask, (additions, references, reported) =>
            new ProviderResponse { Kind = kind, Additions = additions, References = references, Diagnostics = reported });

    private T Ask<T>(RequestKind kind, int declaration, Func<T> ask, Func<Module, T, IReadOnlyList<ProviderDiagnostic>, ProviderResponse> answer)
    {
        var before = new ModuleCounts(_module);
        int reported = _diagnostics.Items.Count;
        T result = ask();
        ProviderResponse response = answer(before.Since(_module), result, [.. _diagnostics.Items.Skip(reported).Select(Recorded)]);
        ProviderRecordWriter.Entry(_record, ProviderRecordWriter.Request(new ProviderRequest(kind, declaration)));
        ProviderRecordWriter.Entry(_record, ProviderRecordWriter.Response(response));
        return result;
    }

    private static ProviderDiagnostic Recorded(Diagnostic diagnostic) => new(
        diagnostic.Code.ToString(),
        ProviderDiagnostic.Error,
        diagnostic.Location,
        diagnostic.Construct,
        diagnostic.Notes,
        DiagnosticFormatter.Message(diagnostic));
}
