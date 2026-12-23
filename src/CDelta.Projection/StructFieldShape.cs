using CDelta.Ir;

namespace CDelta.Projection;

public struct StructFieldShape
{
    public string Name;
    public string Member;
    public TypeId Type;
    public StructFieldRole Role;
    public int Count;
    public bool ConstPointee;
    public bool Optional;
    public string EnumKey;
    public int Owner;
    public int Table;
}
