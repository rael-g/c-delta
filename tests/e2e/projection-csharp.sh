set -euo pipefail

repository="$(cd ../../.. && pwd)"
suite="$PWD"
work="$(mktemp -d)"
trap 'rm -rf -- "${work:?}"' EXIT
project="$work/project"
generated="$work/Generated"

copy_project() {
    mkdir "$project"
    cp -r "../$1/." "$project"
    rm -rf -- "${project:?}/obj" "${project:?}/bin"
    sed -i "s|\.\./\.\./\.\./sdk|$repository/sdk|g" "$project"/*.csproj
}

system_headers() {
    mkdir "$work/headers"
    local header
    for header in "$@"; do
        cp -r "/usr/include/$header" "$work/headers/"
    done
}

project_csharp() {
    local arguments=(project "$project"/*.csproj --lang csharp --out "$generated" "$@")
    $CDC "${arguments[@]}"
    $CDC "${arguments[@]}" --check
    $CDC "${arguments[@]}" --check --target x86_64-windows-gnu --toolchain zig
}

run_suite() {
    local status=0
    cp "$suite/Suite.csproj" "$suite/Program.cs" "$work"
    LD_LIBRARY_PATH="$work/lib" dotnet run --project "$work/Suite.csproj" || status=$?
    test "$status" = 42
}
