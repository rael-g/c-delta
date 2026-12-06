using CDelta.Diagnostics;

namespace CDelta.Frontend.C;

public sealed record AnnotationManifest(string Path, string Text, bool Own);

internal static class AnnotationManifestReader
{
    public static void Read(AnnotationManifest manifest, List<PendingAnnotation> pending, DiagnosticBag diagnostics)
    {
        string[] lines = manifest.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            int comment = line.IndexOf('#', StringComparison.Ordinal);
            if (comment >= 0)
            {
                line = line[..comment];
            }

            line = line.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var where = new Location(manifest.Path, i + 1, 1);
            List<string>? tokens = AnnotationText.SplitAnnotations(line);
            if (tokens is null || tokens.Count < 2)
            {
                diagnostics.Add(DiagnosticCode.CD6017, where, new Note(null, "a manifest line is a key followed by one or more annotations"));
                continue;
            }

            string key = tokens[0];
            if (!AnnotationText.HasCPrefix(key))
            {
                diagnostics.Add(DiagnosticCode.CD6017, where, new Note(null, "the key '" + key + "' names no declaration of a C import"));
                continue;
            }

            string name = AnnotationText.WithoutCPrefix(key);
            string? member = null;
            int dot = name.IndexOf('.', StringComparison.Ordinal);
            if (dot >= 0)
            {
                member = name[(dot + 1)..];
                name = name[..dot];
            }

            if (name.Length == 0 || member is { Length: 0 })
            {
                diagnostics.Add(DiagnosticCode.CD6017, where, new Note(null, "the key '" + key + "' does not parse"));
                continue;
            }

            for (int t = 1; t < tokens.Count; t++)
            {
                ParsedAnnotation? parsed = AnnotationText.Parse(tokens[t], out string error);
                if (parsed is null)
                {
                    diagnostics.Add(DiagnosticCode.CD6017, where, new Note(null, error));
                    continue;
                }

                pending.Add(new PendingAnnotation(SiteKind.Unknown, name, member, parsed, where, true, manifest.Own));
            }
        }
    }
}
