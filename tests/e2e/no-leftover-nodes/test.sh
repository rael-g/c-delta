set -euo pipefail

sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
unset MSBUILDDISABLENODEREUSE DOTNET_CLI_USE_MSBUILD_SERVER UseSharedCompilation
export CDELTA_E2E_MARK="$(basename "$work")"

if [[ ! -d /proc/self ]]; then
    exit 0
fi

hang_seconds=600

marked_nodes() {
    local pid
    for pid in $(pgrep -f 'MSBuild.dll.*nodemode|VBCSCompiler' || true); do
        if tr '\0' '\n' < "/proc/$pid/environ" 2> /dev/null | grep -qx "CDELTA_E2E_MARK=$CDELTA_E2E_MARK"; then
            echo "$pid"
        fi
    done
}

mkdir "$work/app"
references=
for name in l1 l2 l3 l4; do
    mkdir "$work/$name"
    cat > "$work/$name/$name.csproj" <<XML
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Library</OutputType>
  </PropertyGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
XML
    echo "namespace N$name; public static class C { public static int V() => 1; }" > "$work/$name/C.csz"
    references="$references<ProjectReference Include=\"../$name/$name.csproj\" />"
done
cat > "$work/app/app.csproj" <<XML
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    $references
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
XML
echo 'static class Program { static int Main() => 0; }' > "$work/app/Program.csz"
cd "$work/app"

returns() {
    local status=0
    timeout "$hang_seconds" "$@" 2>&1 | cat > "$work/out" || status=$?
    if [[ "$status" == 124 ]]; then
        cat "$work/out"
        exit 1
    fi
    if [[ -n "$(marked_nodes)" ]]; then
        echo "left behind by: $*"
        marked_nodes
        exit 1
    fi
}

returns $CDC build app.csproj
returns $CDC pack
returns $CDC restore
returns $CDC clean
