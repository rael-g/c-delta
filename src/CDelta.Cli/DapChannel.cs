using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace CDelta.Cli;

/// <summary>Reads and writes Debug Adapter Protocol messages framed with a Content-Length header.</summary>
internal sealed class DapChannel(Stream input, Stream output)
{
    private const string LengthHeader = "Content-Length:";

    private readonly object _writing = new();

    /// <summary>The next message, or null when the stream ends.</summary>
    public JsonObject? Read()
    {
        int length = -1;
        while (ReadHeader() is { } header)
        {
            if (header.Length == 0)
            {
                if (length < 0)
                {
                    return null;
                }

                byte[] body = new byte[length];
                return input.ReadAtLeast(body, length, false) < length ? null : JsonNode.Parse(body) as JsonObject;
            }

            if (header.StartsWith(LengthHeader, StringComparison.OrdinalIgnoreCase))
            {
                length = int.Parse(header[LengthHeader.Length..].Trim(), CultureInfo.InvariantCulture);
            }
        }

        return null;
    }

    /// <summary>Writes a message; one the stream can no longer take, broken or already closed, is dropped.</summary>
    public void Write(JsonObject message)
    {
        byte[] body = Encoding.UTF8.GetBytes(message.ToJsonString());
        byte[] header = Encoding.ASCII.GetBytes($"{LengthHeader} {body.Length}\r\n\r\n");
        lock (_writing)
        {
            try
            {
                output.Write(header);
                output.Write(body);
                output.Flush();
            }
            catch (Exception error) when (error is IOException or ObjectDisposedException)
            {
            }
        }
    }

    private string? ReadHeader()
    {
        var line = new StringBuilder();
        int next;
        while ((next = input.ReadByte()) >= 0)
        {
            if (next == '\n')
            {
                return line.ToString().TrimEnd('\r');
            }

            line.Append((char)next);
        }

        return null;
    }
}
