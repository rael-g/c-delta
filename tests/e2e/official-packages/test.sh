set -euo pipefail

repository="$(cd ../../.. && pwd)"
source ../sdk-common.sh

application
mkdir "$work/repository"
cp -r "$repository/packages" "$repository/sdk" "$work/repository/"
for name in CDelta.Testing.Substitutes CDelta.Composition; do
    dotnet pack "$work/repository/packages/$name/$name.csproj" -p:Version="$version" -p:CDeltaCdc="${CDC#dotnet }" -o "$work/feed" > "$work/pack" 2>&1 || { cat "$work/pack"; exit 1; }
done

cd "$work/my-app"
cat > my-app.csproj <<END
<Project Sdk="CDelta.Sdk/$version">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="CDelta.Testing.Substitutes" Version="$version" />
    <PackageReference Include="CDelta.Composition" Version="$version" />
  </ItemGroup>
</Project>
END
cat > Program.csz <<'END'
using CDelta.Composition;
using CDelta.Testing.Substitutes;
using Std;

interface IDevice
{
    int Read();
}

[Substitute<IDevice>]
partial struct FakeDevice;

struct Counter
{
    public int Value;
}

[Composition]
[Root<Counter>]
ref partial struct Graph;

static class Program
{
    static void Main()
    {
    }

    [Test]
    static Result Answers()
    {
        var device = new FakeDevice();
        device.When.Read.Returns(7);
        Assert.Equal(7, device.Read()).Try();
        var graph = new Graph();
        graph.Counter().Value = 3;
        Assert.Equal(3, graph.Counter().Value).Try();
        return default;
    }
}
END
$CDC test my-app.csproj > "$work/test" 2>&1 || { cat "$work/test"; exit 1; }
grep -q '^1 passed, 0 failed$' "$work/test" || { cat "$work/test"; exit 1; }
