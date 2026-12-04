using CDelta;
using Std;
using System;

static class Program
{
    static unsafe int Main()
    {
        byte* storage = stackalloc byte[512];
        var buffer = new Span<byte>(storage, 512);
        if (!Is(string.Format(buffer, $"{0.0} {-0.0} {1.5} {-2.25} {100.0} {0.1} {0.1 + 0.2} {1.0 / 3.0}"), "0 -0 1.5 -2.25 100 0.1 0.30000000000000004 0.3333333333333333")) return 1;
        if (!Is(string.Format(buffer, $"{1e15} {1.5e15} {1e14} {1e-5} {1e-6} {1.7976931348623157E+308} {5E-324}"), "1E+15 1.5E+15 100000000000000 0.00001 1E-06 1.7976931348623157E+308 5E-324")) return 2;
        if (!Is(string.Format(buffer, $"{0.1f} {3.4028235E+38f} {1e7f} {1000000f} {16777216f}"), "0.1 3.4028235E+38 1E+07 1000000 1.6777216E+07")) return 3;
        double zero = 0.0;
        if (!Is(string.Format(buffer, $"{1.0 / zero} {-1.0 / zero} {zero / zero}"), "Infinity -Infinity NaN")) return 4;
        if (!Is(string.Format(buffer, $"{3.14159:F2} {2.5:F0} {-0.125:F2} {9.999:F2} {1234.5:F} {0.004:F2} {1e20:F1}"), "3.14 3 -0.13 10.00 1234.50 0.00 100000000000000000000.0")) return 5;
        if (!Is(string.Format(buffer, $"{1234.5678:E2} {0.0:e1} {9.9999:E1} {5E-324:E3} {1.0:E}"), "1.23E+003 0.0e+000 1.0E+001 4.941E-324 1.000000E+000")) return 6;
        return 0;
    }

    static bool Is(Result<string> made, string expected)
    {
        if (!made.TryGet(out string text, out _)) return false;
        if (text == expected) return true;
        _ = Console.WriteLine(text);
        return false;
    }
}
