using CDelta.Diagnostics;

namespace CDelta.Ir;

public static class ProviderRecordReader
{
    public static ProviderRecord? Read(ReadOnlySpan<byte> record)
    {
        var entries = new IrBinaryCursor(record);
        RecordedFacts? facts = ReadFacts(Entry(ref entries));
        Module? module = IrBinaryReader.Read(Entry(ref entries));
        if (entries.Failed || facts is null || module is null)
        {
            return null;
        }

        var exchanges = new List<ProviderExchange>();
        while (!entries.Complete && !entries.Failed)
        {
            ProviderRequest? request = ReadRequest(Entry(ref entries));
            ProviderResponse? response = ReadResponse(Entry(ref entries));
            if (entries.Failed || request is not { } asked || response is null || response.Kind != asked.Kind)
            {
                return null;
            }

            exchanges.Add(new ProviderExchange(asked, response));
        }

        return new ProviderRecord(facts, module, exchanges);
    }

    private static ReadOnlySpan<byte> Entry(ref IrBinaryCursor entries) => entries.Take(entries.Int());

    private static RecordedFacts? ReadFacts(ReadOnlySpan<byte> payload)
    {
        var cursor = new IrBinaryCursor(payload);
        int mode = cursor.Int();
        Target target = IrBinaryReader.ReadTarget(ref cursor);
        bool linkLibC = cursor.Bool();
        bool isTest = cursor.Bool();
        var options = new List<RecordedOption>();
        for (int i = cursor.Count(); i > 0; i--)
        {
            string name = cursor.Text();
            string value = cursor.Text();
            options.Add(new RecordedOption(name, value, cursor.Bool() ? cursor.Text() : null));
        }

        string packageRoot = cursor.Text();
        List<RecordedRoot>? roots = null;
        if (cursor.Bool())
        {
            roots = [];
            for (int i = cursor.Count(); i > 0; i--)
            {
                roots.Add(new RecordedRoot(cursor.Text(), cursor.Text()));
            }
        }

        RecordedHook? hook = null;
        if (cursor.Bool())
        {
            int kind = cursor.Int();
            var inputs = new List<RecordedInput>();
            for (int i = cursor.Count(); i > 0; i--)
            {
                inputs.Add(new RecordedInput(cursor.Text(), cursor.Text(), cursor.Take(cursor.Count()).ToArray()));
            }

            hook = new RecordedHook(kind, inputs, cursor.Text());
        }

        return cursor.Complete ? new RecordedFacts(mode, target, linkLibC, isTest, options, packageRoot, roots, hook) : null;
    }

    private static ProviderRequest? ReadRequest(ReadOnlySpan<byte> payload)
    {
        var cursor = new IrBinaryCursor(payload);
        if (!IrBinaryReader.ReadHeader(ref cursor))
        {
            return null;
        }

        var request = new ProviderRequest((RequestKind)cursor.Int(), cursor.Int());
        return cursor.Complete && Enum.IsDefined(request.Kind) ? request : null;
    }

    private static ProviderResponse? ReadResponse(ReadOnlySpan<byte> payload)
    {
        var cursor = new IrBinaryCursor(payload);
        if (!IrBinaryReader.ReadHeader(ref cursor))
        {
            return null;
        }

        var kind = (RequestKind)cursor.Int();
        var additions = new Module(string.Empty);
        IrBinaryReader.ReadTables(ref cursor, additions);
        Body? body = null;
        var ids = new List<int>();
        bool hasErrors = false;
        var references = new List<Reference>();
        switch (kind)
        {
            case RequestKind.Lower:
                body = cursor.Bool() ? IrBinaryReader.ReadBody(ref cursor) : null;
                break;
            case RequestKind.HasErrors:
                hasErrors = cursor.Bool();
                break;
            case RequestKind.StructReferences:
            case RequestKind.EnumReferences:
            case RequestKind.UnionReferences:
            case RequestKind.InterfaceReferences:
            case RequestKind.FunctionReferences:
                for (int i = cursor.Count(); i > 0; i--)
                {
                    references.Add(new Reference(cursor.TypeId(), cursor.Span(), (ReferenceRole)cursor.Int()));
                }

                break;
            default:
                for (int i = cursor.Count(); i > 0; i--)
                {
                    ids.Add(cursor.Int());
                }

                break;
        }

        List<ProviderDiagnostic> diagnostics = ReadDiagnostics(ref cursor);
        return cursor.Complete
            ? new ProviderResponse { Kind = kind, Additions = additions, Body = body, Ids = ids, HasErrors = hasErrors, References = references, Diagnostics = diagnostics }
            : null;
    }

    private static List<ProviderDiagnostic> ReadDiagnostics(ref IrBinaryCursor cursor)
    {
        var diagnostics = new List<ProviderDiagnostic>();
        for (int i = cursor.Count(); i > 0; i--)
        {
            string code = cursor.Text();
            byte severity = cursor.Byte();
            Location location = Position(ref cursor);
            string construct = cursor.Text();
            var notes = new List<Note>();
            for (int note = cursor.Count(); note > 0; note--)
            {
                Location? at = cursor.Bool() ? Position(ref cursor) : null;
                notes.Add(new Note(at, cursor.Text()));
            }

            diagnostics.Add(new ProviderDiagnostic(code, severity, location, construct, notes, cursor.Text()));
        }

        return diagnostics;
    }

    private static Location Position(ref IrBinaryCursor cursor) => new(cursor.Text(), cursor.Int(), cursor.Int());
}
