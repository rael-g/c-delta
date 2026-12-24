using CDelta.Ir;

namespace CDelta.Projection;

public struct StatusType
{
    public string Key;
    public bool FromEnum;
    public string Name;
    public string ErrorName;
    public TypeId Underlying;
    public string UnderlyingCType;
    public bool HasMask;
    public Int128 Mask;
    public List<StatusMember> Members;

    private const int NegativeError = -1;
    private const int PositiveError = 1;

    /// <summary>
    /// The value of the first error member; with no error member, -1 when the status is
    /// non-negative on success and 1 otherwise.
    /// </summary>
    public readonly Int128 FirstError(bool nonNegative)
    {
        foreach (StatusMember member in Members)
        {
            if (!member.Success)
            {
                return member.Value;
            }
        }

        return nonNegative ? NegativeError : PositiveError;
    }
}
