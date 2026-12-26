using CDelta.Ir;

namespace CDelta.Projection;

public struct FunctionShape
{
    public const int None = -1;

    public FunctionId Function;
    public TypeId RawReturn;
    public string Key;
    public string Refusal;
    public int Receiver;
    public bool Release;
    public int Status;
    public ReturnRole Return;
    public int ReturnOwner;
    public bool ReturnOptional;
    public string ReturnEnumKey;
    public bool ReturnEnumFlags;
    public int ReturnTable;
    public bool ReturnConst;
    public bool ReturnBytes;
    public int ReturnCount;
    public List<ParamShape> Params;
    public List<Int128> Successes;
    public bool StatusNonNegative;
    public int EnumerateCount;
    public int EnumerateItems;
    public Int128? EnumerateIncomplete;

    public readonly IEnumerable<ParamShape> Outputs => Params.Where(item => item.Output && item.Role is ParamRole.Out or ParamRole.ReturnCount or ParamRole.Written or ParamRole.Dropped);

    public readonly ParamShape? OptionalReceiver => Params.Where(item => item.Role == ParamRole.Object && item.Optional).Select(item => (ParamShape?)item).FirstOrDefault();

    public readonly bool IsProjected => Refusal.Length == 0;

    public readonly bool IsTyped => (Return == ReturnRole.Typed && !ReturnBytes) || Params.Exists(item => (item.Role == ParamRole.Typed || item.TypedOut) && !item.Bytes);

    public readonly bool IsTypedTable => Return == ReturnRole.TypedTable || Params.Exists(item => item.Role == ParamRole.TypedTable || item.TypedTable || item.TypedTableCallbackParams > 0);
}
