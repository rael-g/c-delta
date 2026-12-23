set -euo pipefail

repository="$(cd ../../.. && pwd)"
suite="$PWD"
work="$(mktemp -d)"
trap 'rm -rf -- "${work:?}"' EXIT
project="$work/project"
generated="$work/generated"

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

project_zig() {
    local arguments=(project "$project"/*.csproj --lang zig --out "$generated" "$@")
    $CDC "${arguments[@]}"
    $CDC "${arguments[@]}" --check
    $CDC "${arguments[@]}" --check --target x86_64-windows-gnu --toolchain zig
}

run_suite() {
    cp "$suite/tests.zig" "$generated/tests.zig"
    zig test "$generated/tests.zig" --cache-dir "$work/zig-cache" "$@"
}
