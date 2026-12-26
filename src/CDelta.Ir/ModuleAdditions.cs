namespace CDelta.Ir;

internal readonly struct ModuleCounts(Module module)
{
    private readonly int _packages = module.Packages.Count;
    private readonly int _sources = module.Sources.Count;
    private readonly int _strings = module.Strings.Count;
    private readonly int _types = module.Types.Count;
    private readonly int _sigs = module.Sigs.Count;
    private readonly int _typeLists = module.TypeLists.Count;
    private readonly int _constants = module.Constants.Count;
    private readonly int _bytes = module.Bytes.Count;
    private readonly HashSet<string> _errorNames = [.. module.ErrorNames.Keys];
    private readonly int _attributes = module.Attributes.Count;
    private readonly int _attributeArgs = module.AttributeArgs.Count;
    private readonly int _params = module.Params.Count;
    private readonly int _typeParams = module.TypeParams.Count;
    private readonly int _fields = module.Fields.Count;
    private readonly int _enumMembers = module.EnumMembers.Count;
    private readonly int _enums = module.Enums.Count;
    private readonly int _opaques = module.Opaques.Count;
    private readonly int _unions = module.Unions.Count;
    private readonly int _unionMembers = module.UnionMembers.Count;
    private readonly int _cImports = module.CImports.Count;
    private readonly int _interfaces = module.Interfaces.Count;
    private readonly int _interfaceMethods = module.InterfaceMethods.Count;
    private readonly int _interfaceBases = module.InterfaceBases.Count;
    private readonly int _impls = module.Impls.Count;
    private readonly int _implMethods = module.ImplMethods.Count;
    private readonly int _constrainedRefs = module.ConstrainedRefs.Count;
    private readonly int _structs = module.Structs.Count;
    private readonly int _globals = module.Globals.Count;
    private readonly int _functions = module.Functions.Count;
    private readonly int _bodies = module.Bodies.Count;

    public Module Since(Module grown)
    {
        var additions = new Module(string.Empty);
        additions.Packages.Clear();
        Tail(grown.Packages, _packages, additions.Packages);
        Tail(grown.Sources, _sources, additions.Sources);
        Tail(grown.Strings, _strings, additions.Strings);
        Tail(grown.Types, _types, additions.Types);
        Tail(grown.Sigs, _sigs, additions.Sigs);
        Tail(grown.TypeLists, _typeLists, additions.TypeLists);
        Tail(grown.Constants, _constants, additions.Constants);
        Tail(grown.Bytes, _bytes, additions.Bytes);
        foreach ((string name, int code) in grown.ErrorNames)
        {
            if (!_errorNames.Contains(name))
            {
                additions.ErrorNames.Add(name, code);
            }
        }

        Tail(grown.Attributes, _attributes, additions.Attributes);
        Tail(grown.AttributeArgs, _attributeArgs, additions.AttributeArgs);
        Tail(grown.Params, _params, additions.Params);
        Tail(grown.TypeParams, _typeParams, additions.TypeParams);
        Tail(grown.Fields, _fields, additions.Fields);
        Tail(grown.EnumMembers, _enumMembers, additions.EnumMembers);
        Tail(grown.Enums, _enums, additions.Enums);
        Tail(grown.Opaques, _opaques, additions.Opaques);
        Tail(grown.Unions, _unions, additions.Unions);
        Tail(grown.UnionMembers, _unionMembers, additions.UnionMembers);
        Tail(grown.CImports, _cImports, additions.CImports);
        Tail(grown.Interfaces, _interfaces, additions.Interfaces);
        Tail(grown.InterfaceMethods, _interfaceMethods, additions.InterfaceMethods);
        Tail(grown.InterfaceBases, _interfaceBases, additions.InterfaceBases);
        Tail(grown.Impls, _impls, additions.Impls);
        Tail(grown.ImplMethods, _implMethods, additions.ImplMethods);
        Tail(grown.ConstrainedRefs, _constrainedRefs, additions.ConstrainedRefs);
        Tail(grown.Structs, _structs, additions.Structs);
        Tail(grown.Globals, _globals, additions.Globals);
        Tail(grown.Functions, _functions, additions.Functions);
        Tail(grown.Bodies, _bodies, additions.Bodies);
        return additions;
    }

    private static void Tail<T>(List<T> grown, int start, List<T> into)
    {
        for (int i = start; i < grown.Count; i++)
        {
            into.Add(grown[i]);
        }
    }
}

internal static class ModuleAdditions
{
    public static void Apply(Module module, Module additions)
    {
        module.Packages.AddRange(additions.Packages);
        module.Sources.AddRange(additions.Sources);
        foreach (string value in additions.Strings)
        {
            IrTables.AddString(module, value);
        }

        foreach (TypeNode node in additions.Types)
        {
            IrTables.AddType(module, node);
        }

        foreach (SigNode node in additions.Sigs)
        {
            IrTables.AddSig(module, node);
        }

        foreach (int[] list in additions.TypeLists)
        {
            IrTables.AddTypeList(module, list);
        }

        foreach (ConstNode node in additions.Constants)
        {
            IrTables.AddConstant(module, node);
        }

        foreach (byte[] data in additions.Bytes)
        {
            IrTables.AddBytes(module, data);
        }

        foreach ((string name, int code) in additions.ErrorNames)
        {
            module.ErrorNames[name] = code;
        }

        ApplySideTables(module, additions);
        ApplyDeclarations(module, additions);
    }

    private static void ApplySideTables(Module module, Module additions)
    {
        module.Attributes.AddRange(additions.Attributes);
        module.AttributeArgs.AddRange(additions.AttributeArgs);
        module.Params.AddRange(additions.Params);
        module.TypeParams.AddRange(additions.TypeParams);
        module.Fields.AddRange(additions.Fields);
        module.EnumMembers.AddRange(additions.EnumMembers);
        module.UnionMembers.AddRange(additions.UnionMembers);
        module.CImports.AddRange(additions.CImports);
        module.InterfaceMethods.AddRange(additions.InterfaceMethods);
        module.InterfaceBases.AddRange(additions.InterfaceBases);
        module.ImplMethods.AddRange(additions.ImplMethods);
        module.ConstrainedRefs.AddRange(additions.ConstrainedRefs);
    }

    private static void ApplyDeclarations(Module module, Module additions)
    {
        foreach (EnumDecl declaration in additions.Enums)
        {
            module.EnumsByKey.TryAdd(module.Text(declaration.Key), new EnumId(module.Enums.Count));
            module.Enums.Add(declaration);
        }

        foreach (OpaqueDecl declaration in additions.Opaques)
        {
            module.OpaquesByKey.TryAdd(module.Text(declaration.Key), new OpaqueId(module.Opaques.Count));
            module.Opaques.Add(declaration);
        }

        foreach (UnionDecl declaration in additions.Unions)
        {
            module.UnionsByKey.TryAdd(module.Text(declaration.Key), new UnionId(module.Unions.Count));
            module.Unions.Add(declaration);
        }

        foreach (InterfaceDecl declaration in additions.Interfaces)
        {
            module.InterfacesByKey.TryAdd(module.Text(declaration.Key), new InterfaceId(module.Interfaces.Count));
            module.Interfaces.Add(declaration);
        }

        module.Impls.AddRange(additions.Impls);
        foreach (StructDecl declaration in additions.Structs)
        {
            module.StructsByKey.TryAdd(module.Text(declaration.Key), new StructId(module.Structs.Count));
            module.Structs.Add(declaration);
        }

        foreach (GlobalDecl declaration in additions.Globals)
        {
            module.GlobalsByKey.TryAdd(module.Text(declaration.Key), new GlobalId(module.Globals.Count));
            module.Globals.Add(declaration);
        }

        foreach (FunctionDecl declaration in additions.Functions)
        {
            module.FunctionsByKey.TryAdd(module.Text(declaration.Key), new FunctionId(module.Functions.Count));
            module.Functions.Add(declaration);
        }

        module.Bodies.AddRange(additions.Bodies);
    }
}
