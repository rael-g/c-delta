#!/usr/bin/env bash
set -euo pipefail

docs_prefix=docs/

# usage: push-scope.sh <recorded-tree> [<pushed-tree>...]
# Prints skip when every pushed tree is the recorded one, docs when every path that differs lies
# under docs/, and full otherwise, including when no tree is recorded.
recorded="${1:-}"
if [[ -z "$recorded" ]]; then
    echo full
    exit 0
fi
shift

scope=skip
for tree in "$@"; do
    if [[ "$tree" == "$recorded" ]]; then
        continue
    fi
    scope=docs
    while IFS= read -r -d '' path; do
        if [[ "$path" != "$docs_prefix"* ]]; then
            echo full
            exit 0
        fi
    done < <(git diff-tree -r --name-only --no-renames -z "$recorded" "$tree")
done
echo "$scope"
