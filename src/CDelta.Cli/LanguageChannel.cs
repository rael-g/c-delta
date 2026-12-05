using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace CDelta.Cli;

internal sealed class LanguageChannel(Stream input, Stream output)
{
    private const string LengthHeader = "Content-Length:";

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

    public void Write(JsonObject message)
    {
        message["jsonrpc"] = "2.0";
        byte[] body = Encoding.UTF8.GetBytes(message.ToJsonString());
        output.Write(Encoding.ASCII.GetBytes($"{LengthHeader} {body.Length}\r\n\r\n"));
        output.Write(body);
        output.Flush();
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
