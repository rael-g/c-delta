#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
source eng/dotnet-env.sh

case "$(uname -m)" in
    aarch64) runtime=linux-arm64 ;;
    *) runtime=linux-x64 ;;
esac

dotnet publish src/CDelta.Editor -c Release -r "$runtime" --self-contained -o artifacts/editor
