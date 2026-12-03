#!/usr/bin/env bash
# Builds, tests and optionally publishes Clipboard Inspector on Linux/macOS.
#   ./scripts/build.sh                          restore, build, test
#   ./scripts/build.sh --coverage               also collect code coverage
#   ./scripts/build.sh --skip-tests             restore and build only
#   ./scripts/build.sh --require-clipboard      fail (instead of skip) the macOS pasteboard tests when the pasteboard is not accessible
#   ./scripts/build.sh --publish linux-x64      also publish a self-contained single-file build
#   ./scripts/build.sh --configuration Debug    build configuration (default: Release, or $CONFIGURATION)
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
solution="$root/ClipboardInspector.slnx"
configuration="${CONFIGURATION:-Release}"
publish_rid=""
skip_tests=false
coverage=false

while [[ $# -gt 0 ]]; do
  case "$1" in
    --publish) publish_rid="$2"; shift 2 ;;
    --configuration) configuration="$2"; shift 2 ;;
    --skip-tests) skip_tests=true; shift ;;
    --coverage) coverage=true; shift ;;
    --require-clipboard) export CLIPBOARD_TESTS_REQUIRED=1; shift ;;
    *) echo "Unknown argument: $1" >&2; exit 2 ;;
  esac
done

echo "==> Restore"
dotnet restore "$solution"

echo "==> Build"
dotnet build "$solution" --configuration "$configuration" --no-restore

if [[ "$skip_tests" == false ]]; then
  echo "==> Test"
  test_args=(test "$solution" --configuration "$configuration" --no-build
    --results-directory "$root/artifacts/TestResults" --logger trx)
  if [[ "$coverage" == true ]]; then
    test_args+=(--collect "XPlat Code Coverage")
  fi
  dotnet "${test_args[@]}"
fi

if [[ -n "$publish_rid" ]]; then
  echo "==> Publish $publish_rid"
  dotnet publish "$root/src/ClipboardInspector.App/ClipboardInspector.App.csproj" \
    --configuration "$configuration" --runtime "$publish_rid" --self-contained true \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none \
    --output "$root/artifacts/publish/$publish_rid"
  echo "Published: $root/artifacts/publish/$publish_rid"
fi
