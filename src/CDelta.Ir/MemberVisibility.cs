namespace CDelta.Ir;

/// <summary>The accessibility of a member as reflection reports it, in the order of the corelib's <c>Visibility</c>.</summary>
public enum MemberVisibility
{
    Public,
    Internal,
    Private,
    File,
}
