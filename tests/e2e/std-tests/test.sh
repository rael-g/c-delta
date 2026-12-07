set -euo pipefail

cd "$root/lib/std"
$CDC test CDelta.Std.csproj | tail -1 | grep -q ' passed, 0 failed$'
