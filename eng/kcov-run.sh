#!/usr/bin/env bash
set -eu

pattern="$1"
prefix="$2"
shift 2

exec kcov "$pattern" "$(mktemp -d "$prefix.XXXXXX")" "$@"
