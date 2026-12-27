using CDelta.Core;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Conformance.Tests;

internal static class HandBuiltRecord
{
    public static ProviderRecord EveryRequestKind()
    {
        Assert.True(TargetTable.TryGet("x86_64-linux-gnu", out Target target));
        var facts = new RecordedFacts(
            (int)BuildMode.ReleaseFast,
            target,
            false,
            true,
            [new RecordedOption("Plain", "value", null), new RecordedOption("Typed", "1", "int")],
            "/pacote/ação",
            [new RecordedRoot("Dep", "/pacote/dependência")],
            new RecordedHook(1, [new RecordedInput("ação.txt", "/dados/ação.txt", [0, byte.MaxValue])], "0f"));
        Reference[] references =
        [
            new(new TypeId(1), new SourceSpan(new SourceId(2), 3, 4), ReferenceRole.FieldType),
            new(TypeId.None, SourceSpan.None),
        ];
        var diagnostic = new ProviderDiagnostic(
            "CS0165",
            ProviderDiagnostic.Warning,
            new Location("fontes/ação.csz", 3, 4),
            "a local 'número'",
            [new Note(null, "sem posição"), new Note(new Location("fontes/é.csz", 1, 2), "com posição")],
            "Use of unassigned local variable 'número'");
        var exchanges = new List<ProviderExchange>();
        foreach (RequestKind kind in Enum.GetValues<RequestKind>())
        {
            var additions = new Module(string.Empty);
            additions.Packages.Clear();
            additions.Intern("ação");
            additions.ErrorNames.Add("Second", 2);
            additions.ErrorNames.Add("First", 1);
            var response = new ProviderResponse
            {
                Kind = kind,
                Additions = additions,
                Ids = [5, 6],
                HasErrors = true,
                References = references,
                Diagnostics = [diagnostic],
            };
            exchanges.Add(new ProviderExchange(new ProviderRequest(kind, (int)kind), response));
        }

        return new ProviderRecord(facts, new Module("Sample") { Target = target }, exchanges);
    }
}
