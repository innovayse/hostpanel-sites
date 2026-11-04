#!/bin/sh
# What:  build-package.sh refuses PREVIEW_ORIGINS the host's link rule could never match (empty, http, a path), before
#        any container starts. A package built that way showed blank "Open stage preview" / "Open live site" links.
# Usage: sh scripts/tests/build-package-origins-test.sh
# Needs: sh and grep only; every case here exits before docker is reached.
set -u
here="$(cd "$(dirname "$0")" && pwd)"
script="$here/../build-package.sh"
failures=0

refused() {
  if PREVIEW_ORIGINS="$1" sh "$script" 1.0.0 /tmp/unused-signing-key.pem test-key >/dev/null 2>&1; then
    echo "FAIL: PREVIEW_ORIGINS='$1' was accepted"
    failures=$((failures + 1))
  else
    echo "ok: PREVIEW_ORIGINS='$1' refused"
  fi
}

refused ""
refused "http://*.sites.test"
refused "https://*.sites.example.com/path"
refused "https://*.sites.example.com,ftp://x.example.com"
refused "*.sites.example.com"

[ "$failures" -eq 0 ] || exit 1
echo "build-package origins: all cases passed"
