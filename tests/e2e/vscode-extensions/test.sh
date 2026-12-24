set -euo pipefail

root="$(cd ../../.. && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

node --test "$root"/editors/vscode/test/*.test.js "$root"/editors/devkit/test/*.test.js > "$work/unit" 2>&1 || { cat "$work/unit"; exit 1; }

for extension in vscode devkit; do
    (cd "$root/editors/$extension" && npx --yes @vscode/vsce package --allow-missing-repository --skip-license -o "$work/$extension.vsix" > "$work/package-$extension" 2>&1) \
        || { cat "$work/package-$extension"; exit 1; }
    test -s "$work/$extension.vsix"
done
unzip -p "$work/devkit.vsix" extension/package.json | grep -q '"cdelta.cdelta"'
! unzip -l "$work/devkit.vsix" | grep -q 'test/'
! unzip -l "$work/vscode.vsix" | grep -q 'test/'
