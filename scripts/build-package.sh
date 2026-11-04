#!/bin/sh
# Builds, assembles, signs and zips the plugin: dist/innovayse-sites-<version>.zip and its .sha256.
# Usage: build-package.sh <version> <private-key-file> <key-id>
#        The key file is an Ed25519 PEM or the base64 raw key hostpanel's PluginSigner writes (see sign-package.sh);
#        the key id is the one the host trusts it under (PluginSigning:OperatorKeys or MaintainerKeys).
# Env:   PREVIEW_ORIGINS  required: comma-separated origins the "Open stage preview" / "Open live site" links may open,
#                         each https://host or https://*.domain with an optional :port (e.g. "https://*.sites.example.com").
#                         The host renders an absolute link only on https and only on a declared origin, so an empty
#                         list or an http origin leaves both links blank on screen.
# Runs the .NET steps in a throwaway SDK container; the key is mounted read-only and never copied into the package.
set -eu
version="$1"
key_id="${3:-}"
key="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"
root="$(cd "$(dirname "$0")/.." && pwd)"
printf '%s' "$version" | grep -Eq '^[0-9]+\.[0-9]+\.[0-9]+$' || { echo "build-package: version must be MAJOR.MINOR.PATCH" >&2; exit 1; }
[ -n "$key_id" ] || { echo "build-package: the signing key id is required (third argument)" >&2; exit 1; }

origins=""
for origin in $(printf '%s' "${PREVIEW_ORIGINS:-}" | tr ',' ' '); do
  # The host's link rule (scheme https, exact host or one *. wildcard, exact port): anything else could never match a link.
  if ! printf '%s' "$origin" | grep -Eq '^https://(\*\.)?[a-z0-9]([a-z0-9.-]*[a-z0-9])?(:[0-9]{1,5})?$'; then
    echo "build-package: PREVIEW_ORIGINS entry '$origin' is not https://host or https://*.domain[:port]" >&2
    exit 1
  fi
  origins="${origins:+$origins, }\"$origin\""
done
[ -n "$origins" ] || { echo "build-package: PREVIEW_ORIGINS is required (the stage and live site links open only on declared origins)" >&2; exit 1; }

rm -rf "$root/out" && mkdir -p "$root/out/innovayse-sites" "$root/dist"
docker volume create hp-plugin-nuget >/dev/null
# A new volume is root-owned; the build runs as the caller.
timeout 120 docker run --rm -v hp-plugin-nuget:/n alpine chown "$(id -u):$(id -g)" /n
timeout 1200 docker run --rm --memory 4g --cpus 2 -u "$(id -u):$(id -g)" -e HOME=/tmp \
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e MALLOC_ARENA_MAX=2 -e NUGET_PACKAGES=/tmp/.nuget \
  -v hp-plugin-nuget:/tmp/.nuget -v "$root":/w -v "$key":/keys/signing.pem:ro -w /w \
  mcr.microsoft.com/dotnet/sdk:9.0 sh -eu -c "
    dotnet publish src/Innovayse.Hostpanel.Plugins.Sites -c Release -o out/publish -m:1 -p:Version=$version -p:InformationalVersion=$version -v q -nologo
    cp out/publish/Innovayse.Hostpanel.Plugins.Sites.dll out/innovayse-sites/
    cp -R package/. out/innovayse-sites/
    sed -i 's|\"version\": \"0.0.0\"|\"version\": \"$version\"|; s|\"externalOrigins\": \[\]|\"externalOrigins\": [$origins]|' out/innovayse-sites/plugin.json
    count=\$(find out/innovayse-sites -name '*.dll' | wc -l)
    [ \"\$count\" -eq 1 ] || { echo 'build-package: the package must hold exactly one DLL' >&2; exit 1; }
    sh scripts/sign-package.sh out/innovayse-sites /keys/signing.pem '$key_id'
    pwsh -NoProfile -Command \"[IO.Compression.ZipFile]::CreateFromDirectory('out/innovayse-sites', 'dist/innovayse-sites-$version.zip')\"
  "
(cd "$root/dist" && sha256sum "innovayse-sites-$version.zip" > "innovayse-sites-$version.zip.sha256")
echo "build-package: $root/dist/innovayse-sites-$version.zip"
