using System.Text;

namespace CDelta.Diagnostics;

public static class DiagnosticFormatter
{
    private const string ConstructPlaceholder = "<construct>";

    public static string Format(Diagnostic diagnostic)
    {
        var text = new StringBuilder();
        string message = DiagnosticRegistry.Messages[diagnostic.Code].Replace('`', '\'');
        if (diagnostic.Construct.Length > 0)
        {
            message = message.Replace(ConstructPlaceholder, diagnostic.Construct);
        }

        text.Append(Where(diagnostic.Location)).Append(": error ").Append(diagnostic.Code).Append(": ")
            .Append(message);
        foreach (Note note in diagnostic.Notes)
        {
            text.Append('\n').Append(Where(note.Location ?? diagnostic.Location)).Append(": note: ").Append(note.Text);
        }

        return text.ToString();
    }

    private static string Where(Location location) =>
        location.Path == Location.Tool || location.Line == 0 ? location.Path : location.Path + "(" + location.Line + "," + location.Column + ")";
}
