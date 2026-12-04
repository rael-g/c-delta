using System.Security.Cryptography;
using System.Text;
using CDelta.Backend.C;

namespace CDelta.Driver;

internal static class BuildIdentifier
{
    private const int Digits = 32;

    public static string Of(CBackendOutput generated, string target, string mode, string toolchain, IReadOnlyList<string> defines)
    {
        string hashed = string.Join('\n', [generated.Program, generated.Libc ?? string.Empty, target, mode, toolchain, .. defines]);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(hashed)))[..Digits];
    }

    public static string Stamp(CBackendOutput generated, string identifier) =>
        generated.Program.Replace(CBackend.BuildIdPlaceholder, identifier, StringComparison.Ordinal);
}
