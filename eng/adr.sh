#!/usr/bin/env bash
# Checks the decision records: the format adr-tools writes, the index it generates, and that a
# record already in origin/main changes only in its Status section.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

dir="$(cat .adr-dir)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

published="$work/published"
mkdir -p "$published"
if ! command -v git > /dev/null; then
    echo "adr: git is not available, published records are not checked" >&2
elif ! base="$(git merge-base HEAD origin/main 2> /dev/null)"; then
    echo "adr: origin/main is not reachable, published records are not checked" >&2
else
    while IFS= read -r path; do
        mkdir -p "$published/$(dirname "$path")"
        git show "$base:$path" > "$published/$path"
    done < <(git ls-tree -r --name-only "$base" -- "$dir/" | grep -E "^$dir/[0-9]+-[^/]*\.md$" || true)
fi

python3 -I - "$dir" "$published" <<'PY'
import os
import re
import sys

directory, published = sys.argv[1:]
RECORD = re.compile(r"^[0-9]+-[^/]*\.md$")
FORMAT = re.compile(
    r"# (?P<number>[0-9]+)\. (?P<title>[^\n]+)\n\n"
    r"Date: [0-9]{4}-[0-9]{2}-[0-9]{2}\n\n"
    r"## Status\n\n(?P<status>(?:(?!## )[^\n]*\n)+?)\n?"
    r"## Context\n\n(?:(?!## )[^\n]*\n)+?\n?"
    r"## Decision\n\n(?:(?!## )[^\n]*\n)+?\n?"
    r"## Consequences\n\n(?:(?!## )[^\n]*\n?)+"
)
LINK = re.compile(r"[A-Z][a-z]+(?: [a-z]+)* \[(?P<title>[^\]]+)\]\((?P<file>[^)]+)\)")
failures = []


def read(path):
    with open(path, encoding="utf-8") as handle:
        return handle.read()


def slug(title):
    return re.sub(rb"[^A-Za-z0-9]+", b"-", title.encode()).decode().lower().strip("-")


def without_status(text):
    return re.sub(r"## Status\n.*?(?=^## )", "", text, count=1, flags=re.S | re.M)


records = sorted(name for name in os.listdir(directory) if RECORD.match(name))
titles = {}
for name in records:
    text = read(os.path.join(directory, name))
    match = FORMAT.fullmatch(text)
    if not match:
        failures.append(f"{directory}/{name}: not the format of a decision record")
        continue
    number, title = int(match["number"]), match["title"]
    titles[name] = f"{number}. {title}"
    if name != f"{number:04d}-{slug(title)}.md":
        failures.append(f"{directory}/{name}: the file name does not match the number and title")

for name in records:
    match = FORMAT.fullmatch(read(os.path.join(directory, name)))
    if not match:
        continue
    lines = [line for line in match["status"].splitlines() if line]
    for line in lines[1:] if not LINK.fullmatch(lines[0]) else lines:
        link = LINK.fullmatch(line)
        if not link:
            failures.append(f"{directory}/{name}: status line is not a link: {line}")
        elif titles.get(link["file"]) != link["title"]:
            failures.append(f"{directory}/{name}: link does not name its record: {line}")

with open("eng/adr-rewritten.txt", encoding="utf-8") as handle:
    rewritten = {int(line) for line in handle.read().split()}

for root, _, names in os.walk(published):
    for name in names:
        path = os.path.relpath(os.path.join(root, name), published)
        if int(name.split("-", 1)[0]) in rewritten:
            continue
        if not os.path.exists(path):
            failures.append(f"{path}: published record removed")
        elif without_status(read(path)) != without_status(read(os.path.join(root, name))):
            failures.append(f"{path}: published record changed outside its Status section")

if failures:
    print("\n".join(failures), file=sys.stderr)
    sys.exit(1)
PY

if command -v adr > /dev/null; then
    if ! adr generate toc | diff -u "$dir/README.md" - >&2; then
        echo "adr: $dir/README.md is not what adr generate toc prints" >&2
        exit 1
    fi
else
    echo "adr: adr-tools is not installed, $dir/README.md is not checked" >&2
fi
