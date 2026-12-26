set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf -- "${work:?}" obj bin' EXIT

project() {
    $CDC project "$1" --lang "$2" --out "$work/$3"
}

for language in csharp zig; do
    project projection-system-headers.csproj "$language" "$language"
    grep -q 'probe_narrow.*layout' "$work/$language/Probe.$language.refusals"
    if grep -q 'probe_same' "$work/$language/Probe.$language.refusals"; then echo "probe_same is refused" >&2; exit 1; fi
done

mkdir "$work/broken"
cp Program.csz Probe.csharp.projection probe.h "$work/broken/"
sed "s|\.\./\.\./\.\./sdk|$(cd ../../.. && pwd)/sdk|g" projection-system-headers.csproj > "$work/broken/broken.csproj"
printf '#ifdef _WIN32\n#error unreadable on this target\n#endif\n' >> "$work/broken/probe.h"
status=0
project "$work/broken/broken.csproj" csharp out > "$work/log" 2>&1 || status=$?
test "$status" = 1
grep -q 'error CD6001' "$work/log"
