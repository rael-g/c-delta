set -euo pipefail

root="$(cd ../../.. && pwd)"
version=1.143.17232
archive="VSCodium-linux-x64-$version.tar.gz"
archive_hash=ca1895aa040bd91a09c709d79eac7862d8c1aa0237fdc25b503deeb8bcd87efd
url="https://github.com/VSCodium/vscodium/releases/download/$version/$archive"
timeout_seconds=600

cache="${XDG_CACHE_HOME:-$HOME/.cache}/cdelta/e2e/vscodium"
mkdir -p "$cache"
verified() {
    [[ -f "$cache/$archive" ]] && [[ "$(sha256sum "$cache/$archive" | cut -d' ' -f1)" == "$archive_hash" ]]
}
if ! verified; then
    curl -fsSL --retry 3 -o "$cache/$archive.part" "$url"
    mv "$cache/$archive.part" "$cache/$archive"
    verified || { rm -f "$cache/$archive"; echo "$archive does not match its pinned SHA-256" >&2; exit 1; }
fi
editor="$cache/$version"
if [[ ! -x "$editor/codium" ]]; then
    staging="$(mktemp -d "$cache/extract.XXXXXX")"
    trap 'rm -rf "$staging"' EXIT
    tar -xzf "$cache/$archive" -C "$staging"
    rm -rf "$editor"
    mv "$staging" "$editor"
    trap - EXIT
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$root/sdk/CDelta.Sdk/Sdk"

mkdir -p "$work/app" "$work/checks" "$work/plain" "$work/bin" "$work/user/User" "$work/extensions" "$work/cache"
cat > "$work/app/app.csproj" <<END_PROJECT
<Project>
  <Import Project="$sdk/Sdk.props" />
  <Import Project="$sdk/Sdk.targets" />
</Project>
END_PROJECT
printf 'static class Program\n{\n    static int Main() => 0;\n}\n' > "$work/app/Program.csz"

cat > "$work/checks/checks.csproj" <<END_PROJECT
<Project>
  <Import Project="$sdk/Sdk.props" />
  <Import Project="$sdk/Sdk.targets" />
</Project>
END_PROJECT
cat > "$work/checks/Checks.csz" <<'END_CHECKS'
using Std;

namespace Sample;

static class Checks
{
    static int Main()
    {
        int total = 20;
        return total - 20;
    }

    [Test]
    static Result Passes()
    {
        int value = 4;
        return Assert.Equal(4, value);
    }

    [Test]
    static Result Fails()
    {
        Console.WriteLine("before failing");
        return Assert.Equal(1, 2);
    }
}
END_CHECKS

for extension in vscode devkit; do
    (cd "$root/editors/$extension" && npx --yes @vscode/vsce package --allow-missing-repository --skip-license -o "$work/$extension.vsix" > "$work/package-$extension" 2>&1) \
        || { cat "$work/package-$extension"; exit 1; }
done

printf '#!/usr/bin/env bash\nexec %s "$@"\n' "$CDC" > "$work/bin/cdc"
chmod +x "$work/bin/cdc"
cat > "$work/user/User/settings.json" <<END_SETTINGS
{
  "cdelta.cdcPath": "$work/bin/cdc",
  "telemetry.telemetryLevel": "off",
  "update.mode": "none",
  "extensions.autoUpdate": false,
  "security.workspace.trust.enabled": false,
  "workbench.startupEditor": "none"
}
END_SETTINGS

export CDELTA_E2E_APP="$work/app"
export CDELTA_E2E_PLAIN="$work/plain"
export CDELTA_E2E_CHECKS="$work/checks"
export CDELTA_E2E_ROOT="$root"
export CDELTA_E2E_REPORT="$work/report"
export CDELTA_E2E_EDITOR="$editor/codium"
export CDELTA_E2E_WORK="$work"
export CDELTA_E2E_OUTER_DISPLAY="${DISPLAY-}"
: > "$work/report"

mkdir -p "$work/xdg/config" "$work/xdg/state" "$work/xdg/data" "$work/xdg/cache" "$work/xdg/runtime"
chmod 700 "$work/xdg/runtime"

cat > "$work/launch.sh" <<'END_LAUNCH'
set -euo pipefail
test -n "${DISPLAY-}" && test "$DISPLAY" != "$CDELTA_E2E_OUTER_DISPLAY" || { echo "DISPLAY is not the virtual one" >&2; exit 1; }
test -z "${WAYLAND_DISPLAY-}" || { echo "WAYLAND_DISPLAY is set" >&2; exit 1; }
export XDG_CONFIG_HOME="$CDELTA_E2E_WORK/xdg/config" XDG_STATE_HOME="$CDELTA_E2E_WORK/xdg/state"
export XDG_DATA_HOME="$CDELTA_E2E_WORK/xdg/data" XDG_CACHE_HOME="$CDELTA_E2E_WORK/xdg/cache"
export XDG_RUNTIME_DIR="$CDELTA_E2E_WORK/xdg/runtime"
for vsix in vscode devkit; do
    "$(dirname "$CDELTA_E2E_EDITOR")/bin/codium" --user-data-dir "$CDELTA_E2E_WORK/user" --extensions-dir "$CDELTA_E2E_WORK/extensions" \
        --install-extension "$CDELTA_E2E_WORK/$vsix.vsix" > /dev/null
done
exec "$CDELTA_E2E_EDITOR" --ozone-platform=x11 \
    --no-sandbox --disable-gpu --disable-updates --disable-workspace-trust --disable-telemetry \
    --user-data-dir "$CDELTA_E2E_WORK/user" --extensions-dir "$CDELTA_E2E_WORK/extensions" \
    --extensionDevelopmentPath="$CDELTA_E2E_ROOT/tests/e2e/vscodium/host" \
    --extensionTestsPath="$CDELTA_E2E_ROOT/tests/e2e/vscodium/runner/index.js" \
    "$CDELTA_E2E_WORK"
END_LAUNCH

group=
stop_group() {
    if [[ -n "$group" ]]; then
        kill -TERM -- "-$group" 2> /dev/null || true
        sleep 1
        kill -KILL -- "-$group" 2> /dev/null || true
    fi
    rm -rf "$work"
}
trap stop_group EXIT
trap 'exit 130' INT TERM

setsid env -u WAYLAND_DISPLAY -u DISPLAY -u XDG_SESSION_TYPE \
    timeout --kill-after=10 "$timeout_seconds" xvfb-run -a bash "$work/launch.sh" > "$work/output" 2>&1 &
group=$!
status=0
wait "$group" || status=$?
if [[ "$status" != 0 ]]; then
    cat "$work/report"
    tail -n 40 "$work/output"
    exit 1
fi
