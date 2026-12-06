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
}
