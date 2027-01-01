namespace CDelta.Frontend.C;

[Flags]
internal enum AnnotationTargets
{
    None = 0,
    Function = 1,
    Parameter = 2,
    Field = 4,
    Struct = 8,
    Enum = 16,
}

internal enum ArgumentKind
{
    Sibling,
    Function,
    Type,
    TypeOrPrefix,
    Word,
    WordOrMember,
    Integer,
    Value,
    Plain,
}

internal sealed record ArgumentSpec(string Name, ArgumentKind Kind, bool Optional = false, string[]? Words = null);

internal sealed record AnnotationSpec(string Name, AnnotationTargets Targets, ArgumentSpec[] Arguments, string[]? Words = null);

internal static class AnnotationVocabulary
{
    public const string Namespace = "ann.";

    private const AnnotationTargets Pointer = AnnotationTargets.Parameter | AnnotationTargets.Field | AnnotationTargets.Function;

    private static readonly string[] _outWhen = ["success", "always"];
    private static readonly string[] _scopes = ["static", "call", "owner", "next"];
    private static readonly string[] _closureScopes = ["call", "once", "owner", "kept", "copied", "replaced"];
    private static readonly string[] _stopWhen = ["nonzero", "true"];
    private static readonly string[] _statusSuccess = ["zero", "nonnegative"];
    private static readonly string[] _typedWords = ["table"];

    private static readonly AnnotationSpec[] _specs =
    [
        new("out", AnnotationTargets.Parameter, [new("when", ArgumentKind.Word, true, _outWhen)]),
        new("inout", AnnotationTargets.Parameter, []),
        new("optional", Pointer, []),
        new("required", Pointer, []),
        new("sequence", AnnotationTargets.Parameter | AnnotationTargets.Field | AnnotationTargets.Function, [new("count", ArgumentKind.Sibling), new("written", ArgumentKind.Sibling, true)]),
        new("enumerate", AnnotationTargets.Function, [new("count", ArgumentKind.Sibling), new("items", ArgumentKind.Sibling), new("incomplete", ArgumentKind.Value, true)]),
        new("text", Pointer, [new("depth", ArgumentKind.Integer, true)]),
        new("enum", Pointer, [new("type", ArgumentKind.Type)]),
        new("bool", Pointer, []),
        new("id", Pointer, []),
        new("default", AnnotationTargets.Parameter | AnnotationTargets.Field, [new("value", ArgumentKind.Value)]),
        new("flags", Pointer | AnnotationTargets.Enum, [new("type", ArgumentKind.Type)]),
        new("chain", AnnotationTargets.Struct, [new("tag", ArgumentKind.Sibling), new("next", ArgumentKind.Sibling)]),
        new("tag", AnnotationTargets.Struct, [new("value", ArgumentKind.Value)]),
        new("size", AnnotationTargets.Struct, [new("field", ArgumentKind.Sibling)]),
        new("owned", Pointer, [new("release", ArgumentKind.Function)]),
        new("owner", AnnotationTargets.Struct, [new("value", ArgumentKind.Sibling), new("release", ArgumentKind.Sibling)]),
        new("consumes", AnnotationTargets.Parameter, []),
        new("parent", AnnotationTargets.Function, [new("param", ArgumentKind.Sibling)]),
        new("borrowed", Pointer, [new("scope", ArgumentKind.Word, false, _scopes), new("param", ArgumentKind.Sibling, true)]),
        new("kept", AnnotationTargets.Parameter, [new("release", ArgumentKind.Function), new("key", ArgumentKind.Sibling)]),
        new("pinned", AnnotationTargets.Struct, []),
        new("status", AnnotationTargets.Function | AnnotationTargets.Enum, [new("type", ArgumentKind.TypeOrPrefix), new("success", ArgumentKind.WordOrMember, false, _statusSuccess), new("mask", ArgumentKind.Integer, true)]),
        new("context", AnnotationTargets.Parameter | AnnotationTargets.Field, [new("callback", ArgumentKind.Sibling), new("index", ArgumentKind.Integer), new("scope", ArgumentKind.Word, false, _closureScopes), new("last", ArgumentKind.Sibling, true), new("size", ArgumentKind.Sibling, true)]),
        new("lent", AnnotationTargets.Parameter, [new("until", ArgumentKind.Sibling)]),
        new("stop", AnnotationTargets.Parameter | AnnotationTargets.Field, [new("when", ArgumentKind.Word, false, _stopWhen)]),
        new("table", AnnotationTargets.Struct, [new("self", ArgumentKind.Plain, true), new("context", ArgumentKind.Plain, true), new("object", ArgumentKind.Plain, true), new("size", ArgumentKind.Sibling, true)]),
        new("typed", Pointer, [], _typedWords),
        new("hidden", AnnotationTargets.Field, []),
    ];

    public static AnnotationSpec? Find(string name)
    {
        foreach (AnnotationSpec spec in _specs)
        {
            if (Namespace + spec.Name == name)
            {
                return spec;
            }
        }

        return null;
    }
}
