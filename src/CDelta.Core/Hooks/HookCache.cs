using System.Security.Cryptography;
using System.Text;
using CDelta.Core.Comptime;

namespace CDelta.Core.Hooks;

internal sealed class HookCache(HookCaching caching, string identity)
{
    private readonly ComptimeCache _entries = new(caching.Directory);
    private readonly string _key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))).ToLowerInvariant();

    public HookOutput? Read()
    {
        caching.Used?.Invoke(_key);
        if (_entries.Read(_key) is not { } payload)
        {
            return null;
        }

        using var reader = new BinaryReader(new MemoryStream(payload), Encoding.UTF8);
        string sources = reader.ReadString();
        if (sources.Length > 0 && sources != caching.SourcesHash)
        {
            return null;
        }

        var output = new HookOutput { AskedForReferences = sources.Length > 0 };
        int added = reader.ReadInt32();
        for (int i = 0; i < added; i++)
        {
            string name = reader.ReadString();
            output.Sources.Add(new HookSource(name, reader.ReadBytes(reader.ReadInt32())));
        }

        int reported = reader.ReadInt32();
        for (int i = 0; i < reported; i++)
        {
            output.Diagnostics.Add(new HookDiagnostic(reader.ReadString(), reader.ReadBoolean(), reader.ReadString(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadString()));
        }

        return output;
    }

    public void Write(HookOutput output)
    {
        caching.Used?.Invoke(_key);
        var payload = new MemoryStream();
        using (var writer = new BinaryWriter(payload, Encoding.UTF8, true))
        {
            writer.Write(output.AskedForReferences ? caching.SourcesHash : string.Empty);
            writer.Write(output.Sources.Count);
            foreach (HookSource source in output.Sources)
            {
                writer.Write(source.Name);
                writer.Write(source.Contents.Length);
                writer.Write(source.Contents);
            }

            writer.Write(output.Diagnostics.Count);
            foreach (HookDiagnostic item in output.Diagnostics)
            {
                writer.Write(item.Id);
                writer.Write(item.IsError);
                writer.Write(item.Path);
                writer.Write(item.Line);
                writer.Write(item.Column);
                writer.Write(item.Message);
            }
        }

        _entries.Write(_key, payload.ToArray());
    }
}
