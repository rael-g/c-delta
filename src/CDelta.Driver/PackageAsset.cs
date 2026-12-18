namespace CDelta.Driver;

internal sealed record PackageAsset(string Directory, bool IsCDelta, bool IsBuildOnly, string Version);
