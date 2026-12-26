namespace CDelta.Ir;

public readonly record struct UnionDecl(StringId Key, StringId Name, SourceSpan Span, TypeId Interface, IdRange Members, TypeId Tag, int Size, int Alignment, StringId? Namespace = null, TypeId? Declaring = null)
{
    public const int NotComputed = -1;
    public const int NoMemberTag = 0;
    public const string DispatcherKeyPrefix = "union:";

    public static int TagOf(int member) => member + 1;
}
