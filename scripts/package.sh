#!/usr/bin/env sh
#
# Stages the plugin folder that is signed and zipped.
#
# Usage: scripts/package.sh <version> <assembly-dir> <output-dir>
#        scripts/package.sh --check-origins
#
# Env:   PREVIEW_ORIGINS  optional: comma-separated extra origins the plugin's links may open,
#                         each https://host or https://*.domain with an optional :port (e.g. "https://*.sites.example.com").
#                         The manifest always lists the AI account's origin, where the connect and add-credits links go;
#                         the host lets links open the reader's own hosting service domains by itself. Entries given here
#                         are added to the list: each must be https and is written into the manifest;
#                         an http or malformed entry could never match a link, so the script refuses it.
#
# The folder holds the plugin assembly, plugin.json and its views, icon.svg (the icon plugin.json names), the licence and
# CHANGELOG.md (the marketplace reads the release notes of the version from it).
# Never copy the build output wholesale. That folder also holds Hostpanel.Sdk.dll and the Microsoft.Extensions.* assemblies;
# the host refuses a package that carries an assembly it already provides (PLUGIN_HOST_ASSEMBLY_REFUSED), and a second
# copy of the SDK would give the process two distinct plugin contracts after which every cast in the host fails.
#
# <assembly-dir> is where Innovayse.Hostpanel.Plugins.Sites.dll was built (src/Innovayse.Hostpanel.Plugins.Sites/bin/Release/net9.0
# after a Release build, or the publish folder). The version and the origins are written into the staged plugin.json; the
# manifest in package/ keeps the placeholders. It never signs: the signature is added by the release workflow (or by
# build-package.sh for a local build), the only places a private key exists.
set -eu

# Checks PREVIEW_ORIGINS (when set) and leaves the JSON list of them in $origins, empty when none were given.
check_origins() {
  origins=""
  for origin in $(printf '%s' "${PREVIEW_ORIGINS:-}" | tr ',' ' '); do
    # The host's link rule (scheme https, exact host or one *. wildcard, exact port): anything else could never match a link.
    if ! printf '%s' "$origin" | grep -Eq '^https://(\*\.)?[a-z0-9]([a-z0-9.-]*[a-z0-9])?(:[0-9]{1,5})?$'; then
      echo "package: PREVIEW_ORIGINS entry '$origin' is not https://host or https://*.domain[:port]" >&2
      exit 1
    fi
    origins="${origins:+$origins, }\"$origin\""
  done
}

if [ "${1:-}" = "--check-origins" ]; then
  check_origins
  exit 0
fi

if [ "$#" -ne 3 ]; then
  echo "usage: $0 <version> <assembly-dir> <output-dir>" >&2
  exit 2
fi

version="$1"
build="$2"
out="$3"
dll="Innovayse.Hostpanel.Plugins.Sites.dll"
root="$(cd "$(dirname "$0")/.." && pwd)"

if ! printf '%s' "$version" | grep -Eq '^[0-9]+\.[0-9]+\.[0-9]+$'; then
  echo "package: version must be MAJOR.MINOR.PATCH" >&2
  exit 1
fi
check_origins

if [ ! -f "$build/$dll" ]; then
  echo "package: $build/$dll is missing: build src/Innovayse.Hostpanel.Plugins.Sites in Release first." >&2
  exit 1
fi

# The folder must be new: a stale file left from an earlier run would be signed along with the rest.
# The script never deletes anything, so an existing folder is a reason to stop, not to clean up.
if [ -e "$out" ]; then
  echo "package: $out already exists: remove it yourself or choose another folder." >&2
  exit 1
fi
mkdir -p -- "$out"
cp -- "$build/$dll" "$out/"
cp -R "$root/package/." "$out/"
cp -- "$root/LICENSE" "$out/"
cp -- "$root/CHANGELOG.md" "$out/"

sed -i "s|\"version\": \"0.0.0\"|\"version\": \"$version\"|" "$out/plugin.json"
grep -q "\"version\": \"$version\"" "$out/plugin.json" || { echo "package: the manifest holds no version placeholder to fill in" >&2; exit 1; }
# The manifest ships the AI account's origin; the given origins are added after it.
shipped='"externalOrigins": ["https://sonik.innovayse.com"'
grep -qF "$shipped]" "$out/plugin.json" || { echo "package: the manifest holds no externalOrigins list to add to" >&2; exit 1; }
if [ -n "$origins" ]; then
  sed -i "s|\"externalOrigins\": \[\"https://sonik.innovayse.com\"\]|$shipped, $origins]|" "$out/plugin.json"
  grep -qF "$shipped, " "$out/plugin.json" || { echo "package: the origins were not written into the manifest" >&2; exit 1; }
fi

# Exactly one assembly, and never one the host provides.
count="$(find "$out" -name '*.dll' | wc -l)"
if [ "$count" -ne 1 ]; then
  echo "package: the package must hold exactly one DLL" >&2
  exit 1
fi
test -f "$out/icon.svg" || { echo "package: icon.svg is missing" >&2; exit 1; }

echo "Staged $out:"
ls -1 "$out"
