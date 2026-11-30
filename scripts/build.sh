#!/usr/bin/env bash
# Builds, tests and optionally publishes Clipboard Inspector on Linux/macOS.
#   ./scripts/build.sh                 restore, build, test
#   ./scripts/build.sh --publish linux-x64
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
solution="$root/ClipboardInspector.slnx"
configuration="${CONFIGURATION:-Release}"
publish_rid=""

while [[ $# -gt 0 ]]; do
  case "$1" in
    --publish) publish_rid="$2"; shift 2 ;;
    --configuration) configuration="$2"; shift 2 ;;
    *) echo "Unknown argument: $1" >&2; exit 2 ;;
  esac
done

dotnet restore "$solution"
dotnet build "$solution" --configuration "$configuration" --no-restore
dotnet test "$solution" --configuration "$configuration" --no-build \
  --results-directory "$root/artifacts/TestResults" --logger trx

if [[ -n "$publish_rid" ]]; then
  dotnet publish "$root/src/ClipboardInspector.App/ClipboardInspector.App.csproj" \
    --configuration "$configuration" --runtime "$publish_rid" --self-contained true \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none \
    --output "$root/artifacts/publish/$publish_rid"
fi
