namespace CDelta.Ir;

internal static class IrTables
{
    public static void AddString(Module module, string value)
    {
        int count = module.Strings.Count;
        module.Intern(value);
        if (module.Strings.Count == count)
        {
            module.Strings.Add(value);
        }
    }

    public static void AddType(Module module, TypeNode node)
    {
        int count = module.Types.Count;
        module.Type(node);
        if (module.Types.Count == count)
        {
            module.Types.Add(node);
        }
    }

    public static void AddSig(Module module, SigNode node)
    {
        int count = module.Sigs.Count;
        module.Sig(node);
        if (module.Sigs.Count == count)
        {
            module.Sigs.Add(node);
        }
    }

    public static void AddTypeList(Module module, int[] items)
    {
        int count = module.TypeLists.Count;
        module.TypeList(items);
        if (module.TypeLists.Count == count)
        {
            module.TypeLists.Add(items);
        }
    }

    public static void AddConstant(Module module, ConstNode node)
    {
        int count = module.Constants.Count;
        module.Constant(node);
        if (module.Constants.Count == count)
        {
            module.Constants.Add(node);
        }
    }

    public static void AddBytes(Module module, byte[] data)
    {
        int count = module.Bytes.Count;
        module.InternBytes(data);
        if (module.Bytes.Count == count)
        {
            module.Bytes.Add(data);
        }
    }
}
