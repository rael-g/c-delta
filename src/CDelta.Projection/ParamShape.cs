using CDelta.Ir;

namespace CDelta.Projection;

public struct ParamShape
{
    public const int None = -1;
    public const int Returned = -2;

    public int Index;
    public string Name;
    public TypeId Type;
    public ParamRole Role;
    public bool Optional;
    public bool Output;
    public bool Bool;
    public bool Always;
    public bool Consumes;
    public bool ConstPointee;
    public string EnumKey;
    public bool EnumFlags;
    public int Owner;
    public int Count;
    public int Written;
    public ConstNode? Default;
    public int Context;
    public int Callback;
    public int ContextIndex;
    public string Stop;
    public CallbackStatus? Status;
    public string Typedef;
    public bool Annotated;
    public List<CallbackParamShape>? CallbackParams;
    public string TagField;
    public Int128 TagValue;
    public int Table;
    public bool TypedTable;
    public bool Text;
    public bool TypedOut;
    public bool OwnedOut;
    public bool StructOut;
    public bool Bytes;
    public CallbackScope Scope;
    public string? KeptRelease;
    public int KeptKey;
    public int Holder;
    public bool Lent;
    public int LentUntil;
    public bool Sized;
    public bool View;
    public bool FailsWhenNull;

    public readonly bool PointerOut => TypedOut || StructOut;

    public readonly bool KeptPastCall => Role == ParamRole.Callback && Scope != CallbackScope.Call;

    public readonly int TypedTableCallbackParams => Role == ParamRole.Callback && CallbackParams is { } parameters
        ? parameters.Count(parameter => parameter.Role == CallbackParamRole.TypedTable)
        : 0;
}
