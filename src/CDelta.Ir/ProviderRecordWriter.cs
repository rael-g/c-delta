using CDelta.Diagnostics;

namespace CDelta.Ir;

public static class ProviderRecordWriter
{
    public static byte[] Write(ProviderRecord record)
    {
        var output = new List<byte>();
        Entry(output, Facts(record.Facts));
        Entry(output, IrBinaryWriter.Write(record.Module));
        foreach (ProviderExchange exchange in record.Exchanges)
        {
            Entry(output, Request(exchange.Request));
            Entry(output, Response(exchange.Response));
        }

        return [.. output];
    }

    internal static void Entry(List<byte> output, byte[] payload)
    {
        IrBinaryWriter.Int(output, payload.Length);
        output.AddRange(payload);
    }

    internal static byte[] Facts(RecordedFacts facts)
    {
        var output = new List<byte>();
        IrBinaryWriter.Int(output, facts.Mode);
        IrBinaryWriter.WriteTargetFields(output, facts.Target);
        IrBinaryWriter.Bool(output, facts.LinkLibC);
        IrBinaryWriter.Bool(output, facts.IsTest);
        IrBinaryWriter.Int(output, facts.Options.Count);
        foreach (RecordedOption option in facts.Options)
        {
            IrBinaryWriter.Text(output, option.Name);
            IrBinaryWriter.Text(output, option.Value);
            IrBinaryWriter.Bool(output, option.Type is not null);
            if (option.Type is { } type)
            {
                IrBinaryWriter.Text(output, type);
            }
        }

        IrBinaryWriter.Text(output, facts.PackageRoot);
        IrBinaryWriter.Bool(output, facts.DependencyRoots is not null);
        if (facts.DependencyRoots is { } roots)
        {
            IrBinaryWriter.Int(output, roots.Count);
            foreach (RecordedRoot root in roots)
            {
                IrBinaryWriter.Text(output, root.PackageName);
                IrBinaryWriter.Text(output, root.Directory);
            }
        }

        IrBinaryWriter.Bool(output, facts.Hook is not null);
        if (facts.Hook is { } hook)
        {
            IrBinaryWriter.Int(output, hook.Kind);
            IrBinaryWriter.Int(output, hook.Inputs.Count);
            foreach (RecordedInput input in hook.Inputs)
            {
                IrBinaryWriter.Text(output, input.Path);
                IrBinaryWriter.Text(output, input.FullPath);
                IrBinaryWriter.Int(output, input.Contents.Length);
                output.AddRange(input.Contents);
            }

            IrBinaryWriter.Text(output, hook.SourcesHash);
        }

        return [.. output];
    }

    internal static byte[] Request(ProviderRequest request)
    {
        var output = new List<byte>();
        IrBinaryWriter.Header(output);
        IrBinaryWriter.Int(output, (int)request.Kind);
        IrBinaryWriter.Int(output, request.Declaration);
        return [.. output];
    }

    internal static byte[] Response(ProviderResponse response)
    {
        var output = new List<byte>();
        IrBinaryWriter.Header(output);
        IrBinaryWriter.Int(output, (int)response.Kind);
        IrBinaryWriter.WriteTables(output, response.Additions);
        Result(output, response);
        Diagnostics(output, response.Diagnostics);
        return [.. output];
    }

    private static void Result(List<byte> output, ProviderResponse response)
    {
        switch (response.Kind)
        {
            case RequestKind.Lower:
                IrBinaryWriter.Bool(output, response.Body is not null);
                if (response.Body is { } body)
                {
                    IrBinaryWriter.WriteBody(output, body);
                }

                break;
            case RequestKind.HasErrors:
                IrBinaryWriter.Bool(output, response.HasErrors);
                break;
            case RequestKind.StructReferences:
            case RequestKind.EnumReferences:
            case RequestKind.UnionReferences:
            case RequestKind.InterfaceReferences:
            case RequestKind.FunctionReferences:
                IrBinaryWriter.Int(output, response.References.Count);
                foreach (Reference reference in response.References)
                {
                    IrBinaryWriter.Int(output, reference.Within.Index);
                    IrBinaryWriter.Span(output, reference.Span);
                    IrBinaryWriter.Int(output, (int)reference.Role);
                }

                break;
            default:
                IrBinaryWriter.Int(output, response.Ids.Count);
                foreach (int id in response.Ids)
                {
                    IrBinaryWriter.Int(output, id);
                }

                break;
        }
    }

    private static void Diagnostics(List<byte> output, IReadOnlyList<ProviderDiagnostic> diagnostics)
    {
        IrBinaryWriter.Int(output, diagnostics.Count);
        foreach (ProviderDiagnostic diagnostic in diagnostics)
        {
            IrBinaryWriter.Text(output, diagnostic.Code);
            output.Add(diagnostic.Severity);
            Position(output, diagnostic.Location);
            IrBinaryWriter.Text(output, diagnostic.Construct);
            IrBinaryWriter.Int(output, diagnostic.Notes.Count);
            foreach (Note note in diagnostic.Notes)
            {
                IrBinaryWriter.Bool(output, note.Location is not null);
                if (note.Location is { } location)
                {
                    Position(output, location);
                }

                IrBinaryWriter.Text(output, note.Text);
            }

            IrBinaryWriter.Text(output, diagnostic.Message);
        }
    }

    private static void Position(List<byte> output, Location location)
    {
        IrBinaryWriter.Text(output, location.Path);
        IrBinaryWriter.Int(output, location.Line);
        IrBinaryWriter.Int(output, location.Column);
    }
}
