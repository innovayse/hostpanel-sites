#!/bin/sh
# What:  PREVIEW_ORIGINS is optional. build-package.sh refuses one the host's link rule could never match (http, a path),
#        before any container starts, and accepts an empty one. package.sh stages the manifest with the shipped
#        externalOrigins list when none is given and with the given origins added to it otherwise.
# Usage: sh scripts/tests/build-package-origins-test.sh
# Needs: sh, grep and mktemp; no case here reaches docker.
set -u
here="$(cd "$(dirname "$0")" && pwd)"
script_dir="$here/.."
script="$script_dir/build-package.sh"
failures=0
staged_count=0
work="$(mktemp -d)"
# A stand-in assembly: package.sh only checks that the file exists and that it is the single DLL.
mkdir -p "$work/build"
: > "$work/build/Innovayse.Hostpanel.Plugins.Sites.dll"

refused() {
  if PREVIEW_ORIGINS="$1" sh "$script" 1.0.0 /tmp/unused-signing-key.pem test-key >/dev/null 2>&1; then
    echo "FAIL: PREVIEW_ORIGINS='$1' was accepted"
    failures=$((failures + 1))
  else
    echo "ok: PREVIEW_ORIGINS='$1' refused"
  fi
}

# Fails unless package.sh --check-origins accepts the origins in $1.
accepted() {
  if PREVIEW_ORIGINS="$1" sh "$script_dir/package.sh" --check-origins >/dev/null 2>&1; then
    echo "ok: PREVIEW_ORIGINS='$1' accepted"
  else
    echo "FAIL: PREVIEW_ORIGINS='$1' was refused"
    failures=$((failures + 1))
  fi
}

# Stages a package into a new folder with PREVIEW_ORIGINS=$1 and fails unless its plugin.json holds $2.
staged() {
  out="$work/stage-$staged_count"
  staged_count=$((staged_count + 1))
  if PREVIEW_ORIGINS="$1" sh "$script_dir/package.sh" 1.2.3 "$work/build" "$out" >/dev/null 2>&1 \
    && grep -qF "$2" "$out/plugin.json" && grep -q '"version": "1.2.3"' "$out/plugin.json"; then
    echo "ok: PREVIEW_ORIGINS='$1' stages $2"
  else
    echo "FAIL: PREVIEW_ORIGINS='$1' did not stage $2"
    failures=$((failures + 1))
  fi
}

refused "http://*.sites.test"
refused "https://*.sites.example.com/path"
refused "https://*.sites.example.com,ftp://x.example.com"
refused "*.sites.example.com"

accepted ""
accepted "https://*.sites.example.com:8443,https://live.example.com"

staged "" '"externalOrigins": ["https://sonik.innovayse.com"]'
staged "https://*.sites.example.com" '"externalOrigins": ["https://sonik.innovayse.com", "https://*.sites.example.com"]'
staged "https://a.example.com,https://*.b.example.com:8443" '"externalOrigins": ["https://sonik.innovayse.com", "https://a.example.com", "https://*.b.example.com:8443"]'

# The temp folder holds only what this test made.
find "$work" -type f -delete
find "$work" -depth -type d -exec rmdir {} +

[ "$failures" -eq 0 ] || exit 1
echo "build-package origins: all cases passed"
