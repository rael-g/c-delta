namespace CDelta.Ir;

/// <summary>The word a provider gives beside each property: its <see cref="MemberVisibility"/> and which accessors it has.</summary>
public static class PropertyFlags
{
    public const int VisibilityMask = 3;

    public const int Getter = 4;

    public const int Setter = 8;
}
