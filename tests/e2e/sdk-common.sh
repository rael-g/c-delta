set -euo pipefail

packages="$(cd ../../.. && pwd)/artifacts/packages"
cache="${XDG_CACHE_HOME:-$HOME/.cache}"
mkdir -p "$cache"
work="$(mktemp -d "$cache/cdelta-sdk.XXXXXX")"
trap 'rm -rf "$work"' EXIT
if command -v cygpath > /dev/null; then
    packages="$(cygpath -m "$packages")"
    work="$(cygpath -m "$work")"
fi
export NUGET_PACKAGES="$work/restored"
if [[ -n "${CDELTA_E2E_SDK_PACKAGES:-}" ]]; then
    export NUGET_FALLBACK_PACKAGES="$CDELTA_E2E_SDK_PACKAGES"
fi
source "$(cd ../../.. && pwd)/eng/dotnet-env.sh"

cat > "$work/nuget.config" <<END
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="cdelta" value="$packages" />
  </packageSources>
</configuration>
END


application() {
    mkdir "$work/my-app"
    cd "$work/my-app"
    $CDC init
    version="$(sed -n 's/.*Sdk="CDelta.Sdk\/\([^"]*\)".*/\1/p' "$work/my-app/my-app.csproj")"
}

package() {
    mkdir -p "$work/$1"
    cat > "$work/$1/$1.csproj" <<END
<Project Sdk="CDelta.Sdk/$version">
  <PropertyGroup>
    <OutputType>$2</OutputType>
    <PackageId>$3</PackageId>
    <Version>1.0.0</Version>
  </PropertyGroup>
  <ItemGroup>
$4
  </ItemGroup>
</Project>
END
}

packs() {
    dotnet pack -o "$work/feed" > "$work/pack" 2>&1 || { cat "$work/pack"; exit 1; }
}

sed "s|<clear />|&<add key=\"local\" value=\"$work/feed\" />|" "$work/nuget.config" > "$work/nuget.with-feed"
mv "$work/nuget.with-feed" "$work/nuget.config"
mkdir -p "$work/feed"

