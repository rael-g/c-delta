using CDelta;
using Std;
using System;

static class Program
{
    static int Main()
    {
        string padded = " \t value 　\r\n";
        if (padded.Trim() != "value") return 1;
        if (padded.TrimStart() != "value 　\r\n") return 2;
        if (padded.TrimEnd() != " \t value") return 3;
        if (" \n ".Trim() != "" || "".Trim() != "" || "é".Trim() != "é") return 4;
        string name = "archive.tar.gz";
        if (!name.StartsWith("arch") || name.StartsWith("tar") || !name.StartsWith("")) return 5;
        if (!name.EndsWith(".gz") || name.EndsWith(".tar")) return 6;
        if (!name.Contains(".tar.") || name.Contains("zip")) return 7;
        if (!Ascii.EqualsIgnoreCase("MiXed-09"u8, "mixed-09"u8)) return 8;
        return Ascii.EqualsIgnoreCase("@"u8, "`"u8) || Ascii.EqualsIgnoreCase("a"u8, "ab"u8) ? 9 : 0;
    }
}
