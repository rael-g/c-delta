#!/usr/bin/env bash
set -euo pipefail

name="$1"
archive="$2"
directory="$3"
attempts=10
url="https://ziglang.org/download/${name##*-}/$name.$archive"
file="$directory/$name.$archive"

complete() {
    if [[ "$archive" == zip ]]; then
        7z t "$file" > /dev/null 2>&1
    else
        tar -tJf "$file" > /dev/null 2>&1
    fi
}

mkdir -p "$directory"
for ((attempt = 1; attempt <= attempts; attempt++)); do
    if [[ -f "$file" ]] && complete; then
        break
    fi
    curl -fsSL -C - --connect-timeout 20 --max-time 300 -o "$file" "$url" || true
done
complete

cd "$directory"
if [[ "$archive" == zip ]]; then
    7z x -y -bd "$name.zip" > /dev/null
else
    tar -xJf "$name.tar.xz"
fi
