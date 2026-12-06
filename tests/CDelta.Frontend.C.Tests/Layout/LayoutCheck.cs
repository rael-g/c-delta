namespace CDelta.Frontend.C.Tests.Layout;

internal enum LayoutGroup
{
    Record,
    FieldOffset,
    FieldSize,
    BitField,
    Enum,
    Constant,
}

internal sealed record LayoutCheck(string Label, string Expected, LayoutGroup Group);

internal sealed record LayoutProbe(string Source, IReadOnlyList<LayoutCheck> Checks, IReadOnlyList<string> Skipped, IReadOnlyDictionary<LayoutGroup, int> Subjects);
