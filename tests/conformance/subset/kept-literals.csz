static class Program
{
    static int Main()
    {
        string regular = "a\tb";
        string verbatim = @"a\tb";
        string raw = """
            a"b
            """;
        int hex = 0x1F;
        int binary = 0b101;
        int grouped = 1_000;
        float single = 1.5f;
        double real = 2.5;
        const char letter = 'a';
        const char newline = '\n';
        bool yes = true;
        if (regular.Bytes.Length != 3) return 1;
        if (verbatim.Bytes.Length != 4) return 2;
        if (raw.Bytes.Length != 3) return 3;
        if (hex != 31 || binary != 5 || grouped != 1000) return 4;
        if (single * 2.0f != 3.0f || real + 0.5 != 3.0) return 5;
        int code = letter + newline;
        if (code != 107) return 6;
        return yes ? 0 : 7;
    }
}
