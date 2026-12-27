#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 2 ]]; then
    echo "usage: registry-compare.sh <stage dumps> <cdelta-stages>" >&2
    exit 2
fi

dumps="$(cd "$1" && pwd)"
stages="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

"$stages" registry > "$work/registry.txt"
if [[ ! -s "$dumps/registry.txt" ]] || ! diff "$dumps/registry.txt" "$work/registry.txt"; then
    echo "registry: differs"
    exit 1
fi

echo "registry: $(wc -l < "$work/registry.txt") codes identical"
