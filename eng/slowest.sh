#!/usr/bin/env bash
set -euo pipefail

shown=10

echo "slowest cases (seconds):"
sort -rn "$1" | awk -v shown="$shown" 'NR <= shown'
