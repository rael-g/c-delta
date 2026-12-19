using System.Security.Cryptography;
using System.Text;
using CDelta.Core.Comptime;
using CDelta.Core.Hooks;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public sealed partial class Instantiator
{
    private bool _blocked;

    bool IComptimeHost.IsConstructed(StructId structure) => _remap.Instances.ContainsKey(structure);

    IReadOnlyList<Reference> IComptimeHost.References(TypeId type)
    {
        _reflections++;
        TypeNode node = _destination.Types[type.Index];
        IReadOnlyList<Reference> found = node.Kind switch
        {
            TypeKind.Struct when _remap.Origin(new StructId(node.A)) is { } structure => _provider.References(structure),
            TypeKind.Enum when _source.EnumsByKey.TryGetValue(_destination.Text(_destination.Enums[node.A].Key), out EnumId enumeration) => _provider.References(enumeration),
            TypeKind.Union when _source.UnionsByKey.TryGetValue(_destination.Text(_destination.Unions[node.A].Key), out UnionId union) => _provider.References(union),
            TypeKind.Interface when _source.InterfacesByKey.TryGetValue(_destination.Text(_destination.Interfaces[node.A].Key), out InterfaceId contract) => _provider.References(contract),
            _ => [],
        };
        return Mapped(found);
    }

    IReadOnlyList<Reference> IComptimeHost.References(StructId declaring, int method)
    {
        _reflections++;
        return Mapped(method < 0 ? [] : _provider.References(Listed(declaring)[method].Source));
    }

    private List<Reference> Mapped(IReadOnlyList<Reference> found)
    {
        Dictionary<int, TypeId>? saved = _remap.Bindings;
        List<Reference> mapped = [.. found.Select(reference => reference with { Within = Declared(reference.Within) })];
        _remap.Bindings = saved;
        return mapped;
    }

    internal HookOutput? RunHook(FunctionId hook, IReadOnlyList<TypeId> types, IReadOnlyList<HookInput> inputs, HookCaching caching)
    {
        _destination.Sources.AddRange(_source.Sources);
        _destination.Packages.AddRange(_source.Packages.Skip(1));
        List<TypeId> listed = [.. types.Select(Declared)];
        FunctionId instance = Reach(hook, []);
        DrainPending();
        if (_diagnostics.HasError || _blocked)
        {
            return null;
        }

        BuildFacts facts = _facts ?? throw new InvalidOperationException("comptime needs the facts of the build");
        string? identity = Identity(hook, instance, listed, inputs, facts);
        HookCache? cache = identity is null ? null : new HookCache(caching, identity);
        if (_diagnostics.HasError || _blocked)
        {
            return null;
        }

        if (cache?.Read() is { } stored)
        {
            return stored;
        }

        var output = new HookOutput();
        var interpreter = new Interpreter(_destination, facts.Target, new TypeLayouts(_destination, facts.Target), this, Interpreter.DefaultQuota, facts) { Hook = output };
        SourceSpan span = _destination.Functions[instance.Index].Span;
        try
        {
            interpreter.Call(instance, interpreter.HookArguments(instance, listed, inputs), span);
        }
        catch (ComptimeAbort)
        {
            return null;
        }
        catch (ComptimeError error)
        {
            Report(error, span);
            return null;
        }

        if (_diagnostics.HasError)
        {
            return null;
        }

        cache?.Write(output);
        return output;
    }

    private string? Identity(FunctionId source, FunctionId hook, IReadOnlyList<TypeId> listed, IReadOnlyList<HookInput> inputs, BuildFacts facts)
    {
        var reflected = new StringBuilder();
        foreach (TypeId type in listed)
        {
            TypeNode node = _destination.Types[type.Index];
            reflected.Append(IrPrinter.TypeText(_destination, type)).Append('\n');
            if (node.Kind != TypeKind.Struct)
            {
                continue;
            }

            foreach (ReflectedMethod method in ((IComptimeHost)this).MethodsOf(new StructId(node.A)).Concat(((IComptimeHost)this).ConstructorsOf(new StructId(node.A))))
            {
                reflected.Append(method.Name).Append(' ').Append(method.IsStatic).Append(' ').Append(IrPrinter.TypeText(_destination, method.Return))
                    .Append(' ').Append(method.Span.File.Index).Append(':').Append(method.Span.Line).Append(':').Append(method.Span.Column);
                foreach (ReflectedParameter parameter in method.Parameters)
                {
                    reflected.Append(' ').Append(parameter.Name).Append(':').Append(parameter.Mode).Append(':').Append(IrPrinter.TypeText(_destination, parameter.Type));
                }

                reflected.Append('\n');
            }
        }

        foreach (GlobalId pending in _uninitialized.Keys.Order().Select(index => new GlobalId(index)).ToList())
        {
            PendingInitializer(pending);
        }

        string printed = IrPrinter.Print(_destination);
        if (printed.Contains(IrTyper.EmbedIntrinsic + "(", StringComparison.Ordinal))
        {
            return null;
        }

        var identity = new StringBuilder();
        identity.Append(typeof(Instantiator).Assembly.ManifestModule.ModuleVersionId).Append(typeof(Module).Assembly.ManifestModule.ModuleVersionId).Append('\n');
        identity.Append(facts.Target.Triple).Append(' ').Append(facts.Mode).Append(' ').Append(facts.LinkLibC).Append(' ').Append(facts.IsTest).Append('\n');
        foreach ((string name, BuildOption option) in facts.Options.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            identity.Append(name).Append('\0').Append(option.Type).Append('\0').Append(option.Value).Append('\n');
        }

        identity.Append(_source.Text(_source.Functions[source.Index].Key)).Append('\n').Append(_destination.Text(_destination.Functions[hook.Index].Key)).Append('\n');
        foreach (HookInput input in inputs)
        {
            identity.Append(input.Path).Append('\0').Append(Convert.ToHexString(SHA256.HashData(input.Contents))).Append('\n');
        }

        return identity.Append(reflected).Append(printed).ToString();
    }

    private void Report(ComptimeError error, SourceSpan hook)
    {
        var notes = new List<Note> { new(error.Origin is { } raised ? At(raised, hook) : null, error.Message) };
        notes.AddRange(error.Chain.Where(site => !site.IsNone && site != hook).Select(site => new Note(At(site, hook), "called from here")));
        _diagnostics.Add(error.Code, At(error.Span, hook), [.. notes]);
    }

    private Location At(SourceSpan span, SourceSpan fallback)
    {
        SourceSpan at = span.IsNone ? fallback : span;
        return new Location(at.IsNone ? _source.Name : _source.Sources[at.File.Index].FullPath, at.Line, at.Column);
    }

    private TypeId Declared(TypeId type)
    {
        TypeNode node = _source.Types[type.Index];
        IdRange parameters = node.Kind switch
        {
            TypeKind.Struct => _source.Structs[node.A].TypeParams,
            TypeKind.Interface => _source.Interfaces[node.A].TypeParams,
            _ => IdRange.Empty,
        };
        var bindings = new Dictionary<int, TypeId>();
        for (int i = 0; i < parameters.Count; i++)
        {
            StringId name = _source.TypeParams[parameters.Start + i];
            bindings[name.Index] = _destination.Type(new TypeNode(TypeKind.Param, TypeFlags.None, _destination.Intern(_source.Text(name)).Index, 0));
        }

        Dictionary<int, TypeId>? saved = _remap.Bindings;
        _remap.Bindings = bindings;
        TypeId mapped;
        if (parameters.Count > 0 && node.Kind == TypeKind.Struct)
        {
            StructId structure = _remap.Struct(new StructId(node.A));
            _destination.Structs[structure.Index] = _destination.Structs[structure.Index] with { TypeParams = IdRange.Empty };
            mapped = _builder.StructType(structure);
        }
        else
        {
            mapped = _remap.Type(type);
        }

        _remap.Bindings = saved;
        return mapped;
    }
}
