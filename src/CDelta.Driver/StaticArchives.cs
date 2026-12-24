using System.Buffers.Binary;
using System.Text;
using CDelta.Toolchain;

namespace CDelta.Driver;

internal static class StaticArchives
{
    private const string ArchiveMagic = "!<arch>\n";
    private const string ThinMagic = "!<thin>\n";
    private const string ShortIndex = "/";
    private const string WideIndex = "/SYM64/";
    private const int HeaderSize = 60;
    private const int NameSize = 16;
    private const int SizeOffset = 48;
    private const int SizeLength = 10;

    public static IEnumerable<string> Linked(IEnumerable<NativeLibrary> libraries, IReadOnlyList<string> directories)
    {
        foreach (NativeLibrary library in libraries.DistinctBy(library => library.Name))
        {
            foreach (string directory in directories)
            {
                string archive = Path.Combine(directory, "lib" + library.Name + ".a");
                if (!library.Static && File.Exists(Path.Combine(directory, "lib" + library.Name + ".so")))
                {
                    break;
                }

                if (File.Exists(archive))
                {
                    yield return archive;
                    break;
                }
            }
        }
    }

    public static IReadOnlyList<string> Symbols(string archive)
    {
        using FileStream file = File.OpenRead(archive);
        Span<byte> header = stackalloc byte[HeaderSize];
        Span<byte> magic = stackalloc byte[ArchiveMagic.Length];
        if (file.ReadAtLeast(magic, magic.Length, false) < magic.Length
            || Encoding.ASCII.GetString(magic) is not (ArchiveMagic or ThinMagic)
            || file.ReadAtLeast(header, header.Length, false) < header.Length)
        {
            return [];
        }

        int width = Encoding.ASCII.GetString(header[..NameSize]).TrimEnd() switch
        {
            ShortIndex => sizeof(uint),
            WideIndex => sizeof(ulong),
            _ => 0,
        };
        if (width == 0)
        {
            return [];
        }

        byte[] index = new byte[int.Parse(Encoding.ASCII.GetString(header.Slice(SizeOffset, SizeLength)), System.Globalization.CultureInfo.InvariantCulture)];
        file.ReadExactly(index);
        long count = width == sizeof(uint) ? BinaryPrimitives.ReadUInt32BigEndian(index) : BinaryPrimitives.ReadInt64BigEndian(index);
        int names = checked((int)(width * (count + 1)));
        return [.. Encoding.UTF8.GetString(index.AsSpan(names)).Split('\0', StringSplitOptions.RemoveEmptyEntries).Take(checked((int)count))];
    }

    public static string? HidingScript(IEnumerable<string> archives, IReadOnlySet<string> exported)
    {
        string[] hidden = [.. archives.SelectMany(Symbols).Where(symbol => !exported.Contains(symbol)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        if (hidden.Length == 0)
        {
            return null;
        }

        var script = new StringBuilder("{\n  local:\n");
        foreach (string symbol in hidden)
        {
            script.Append("    ").Append(symbol[..^1]).Append('[').Append(symbol[^1]).Append("];\n");
        }

        return script.Append("};\n").ToString();
    }
}
