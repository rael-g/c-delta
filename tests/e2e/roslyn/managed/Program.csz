using System.Text;
using CDelta.Roslyn;

for (int i = 1; i + 1 < args.Length; i += 2)
{
    var session = new Session(args[0], args[i]);
    var output = new StringBuilder(session.Diagnostics).Append(session.Ir);
    session.Change(args[i + 1], File.ReadAllText(args[i + 1]) + "\nstatic class AppendedByTheSession { }\n");
    output.Append(session.Diagnostics).Append(session.Ir);
    File.WriteAllText(Path.Combine(args[i], "managed.txt"), output.ToString());
}
