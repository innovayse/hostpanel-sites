#!/bin/sh
# Checks out the hostpanel SDK commit named in sdk.lock into .sdk, and refuses any other commit.
# SDK_SOURCE overrides the repository (a local clone while the pinned commit is not published yet).
set -eu
cd "$(dirname "$0")/.."
# sdk.lock is plain KEY=value lines, read from the plugin root.
# shellcheck disable=SC1091
. ./sdk.lock
source="${SDK_SOURCE:-$SDK_REPOSITORY}"
if [ ! -d .sdk/.git ]; then
  git clone --quiet --no-checkout "$source" .sdk
fi
git -C .sdk fetch --quiet "$source" "$SDK_COMMIT"
git -C .sdk -c advice.detachedHead=false checkout --quiet --force "$SDK_COMMIT"
actual="$(git -C .sdk rev-parse HEAD)"
if [ "$actual" != "$SDK_COMMIT" ]; then
  echo "fetch-sdk: checked out $actual, sdk.lock pins $SDK_COMMIT" >&2
  exit 1
fi
echo "fetch-sdk: hostpanel SDK at $SDK_COMMIT"
