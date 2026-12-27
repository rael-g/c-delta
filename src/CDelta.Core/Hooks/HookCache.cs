using System.Security.Cryptography;
using System.Text;
using CDelta.Core.Comptime;
using CDelta.Ir;

namespace CDelta.Core.Hooks;

internal sealed class HookCache(HookCaching caching, string identity)
{
    private readonly ComptimeCache _entries = new(caching.Directory);
    private readonly string _key = KeyOf(identity);

    public static string KeyOf(string identity) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));

    public HookOutput? Read()
    {
        caching.Used?.Invoke(_key);
        if (_entries.Read(_key) is not { } payload)
        {
            return null;
        }

        var cursor = new IrBinaryCursor(payload);
        string sources = cursor.Text();
        if (sources.Length > 0 && sources != caching.SourcesHash)
        {
            return null;
        }

        var output = new HookOutput { AskedForReferences = sources.Length > 0 };
        for (int i = cursor.Count(); i > 0; i--)
        {
            string name = cursor.Text();
            output.Sources.Add(new HookSource(name, cursor.Take(cursor.Count()).ToArray()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            output.Diagnostics.Add(new HookDiagnostic(cursor.Text(), cursor.Bool(), cursor.Text(), cursor.Int(), cursor.Int(), cursor.Text()));
        }

        return cursor.Complete ? output : null;
    }

    public void Write(HookOutput output)
    {
        caching.Used?.Invoke(_key);
        var payload = new List<byte>();
        IrBinaryWriter.Text(payload, output.AskedForReferences ? caching.SourcesHash : string.Empty);
        IrBinaryWriter.Int(payload, output.Sources.Count);
        foreach (HookSource source in output.Sources)
        {
            IrBinaryWriter.Text(payload, source.Name);
            IrBinaryWriter.Int(payload, source.Contents.Length);
            payload.AddRange(source.Contents);
        }

        IrBinaryWriter.Int(payload, output.Diagnostics.Count);
        foreach (HookDiagnostic item in output.Diagnostics)
        {
            IrBinaryWriter.Text(payload, item.Id);
            IrBinaryWriter.Bool(payload, item.IsError);
            IrBinaryWriter.Text(payload, item.Path);
            IrBinaryWriter.Int(payload, item.Line);
            IrBinaryWriter.Int(payload, item.Column);
            IrBinaryWriter.Text(payload, item.Message);
        }

        _entries.Write(_key, [.. payload]);
    }
}
