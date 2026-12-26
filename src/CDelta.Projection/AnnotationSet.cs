using System.Text;
using CDelta.Ir;

namespace CDelta.Projection;

public readonly struct AnnotationSet(Module module, IdRange range, int callback = AnnotationSet.NoCallback, int slot = AnnotationSet.NoCallback)
{
    public const int NoCallback = -1;
    public const string Prefix = "ann.";
    public const string TypedefName = "c.typedef";
    public const string AnnotatedName = "c.annotated";

    private const string CallbackMark = "cb";

    public bool Has(string name) => Find(name) is not null;

    public AttributeNode? Find(string name)
    {
        if (callback != NoCallback)
        {
            string outer = slot == NoCallback ? string.Empty : CallbackMark + slot.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".";
            int space = name.IndexOf('.', StringComparison.Ordinal) + 1;
            name = name[..space] + outer + CallbackMark + callback.ToString(System.Globalization.CultureInfo.InvariantCulture) + "." + name[space..];
        }

        for (int i = 0; i < range.Count; i++)
        {
            AttributeNode node = module.Attributes[range.Start + i];
            if (module.Text(node.Name) == name)
            {
                return node;
            }
        }

        return null;
    }

    public ConstNode? Argument(string name, string argument)
    {
        if (Find(name) is not { } node)
        {
            return null;
        }

        for (int i = 0; i < node.Args.Count; i++)
        {
            AttributeArg arg = module.AttributeArgs[node.Args.Start + i];
            if (!arg.Name.IsNone && module.Text(arg.Name) == argument)
            {
                return module.Constants[arg.Value.Index];
            }
        }

        return null;
    }

    public List<ConstNode> Arguments(string name, string argument)
    {
        var values = new List<ConstNode>();
        if (Find(name) is not { } node)
        {
            return values;
        }

        for (int i = 0; i < node.Args.Count; i++)
        {
            AttributeArg arg = module.AttributeArgs[node.Args.Start + i];
            if (!arg.Name.IsNone && module.Text(arg.Name) == argument)
            {
                values.Add(module.Constants[arg.Value.Index]);
            }
        }

        return values;
    }

    public string? Word(string name, string argument) =>
        Argument(name, argument) is { Kind: ConstKind.Bytes } node ? Encoding.UTF8.GetString(module.Bytes[node.Bytes.Index]) : null;

    public string? FirstUnnamedText(string name)
    {
        if (Find(name) is not { } node)
        {
            return null;
        }

        for (int i = 0; i < node.Args.Count; i++)
        {
            ConstNode value = module.Constants[module.AttributeArgs[node.Args.Start + i].Value.Index];
            if (value.Kind == ConstKind.Bytes)
            {
                return Encoding.UTF8.GetString(module.Bytes[value.Bytes.Index]);
            }
        }

        return null;
    }

    public Int128? Integer(string name, string argument) =>
        Argument(name, argument) is { Kind: ConstKind.Int } node ? node.Value : null;

    public TypeId? TypeArgument(string name, string argument) =>
        Argument(name, argument) is { Kind: ConstKind.Type } node ? new TypeId((int)node.Value) : null;

    public FunctionId? FunctionArgument(string name, string argument) =>
        Argument(name, argument) is { Kind: ConstKind.Function } node ? new FunctionId((int)node.Value) : null;
}
