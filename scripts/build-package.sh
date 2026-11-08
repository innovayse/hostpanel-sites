#!/bin/sh
# Builds, assembles, signs and zips the plugin: dist/innovayse-sites-<version>.zip and its .sha256.
# Usage: build-package.sh <version> <private-key-file> <key-id>
#        The key file is an Ed25519 PEM or the base64 raw key hostpanel's PluginSigner writes (see sign-package.sh);
#        the key id is the one the host trusts it under (PluginSigning:OperatorKeys or MaintainerKeys).
# Env:   PREVIEW_ORIGINS  optional: comma-separated extra origins the "Open stage preview" / "Open live site" links may open,
#                         each https://host or https://*.domain with an optional :port (e.g. "https://*.sites.example.com").
#                         Leave it empty for a package that works on every Hostpanel install (the host lets the links open
#                         the reader's own hosting service domains). When set, an http or malformed entry is refused.
# Runs the .NET steps in a throwaway SDK container; the key is mounted read-only and never copied into the package.
set -eu
version="$1"
key_id="${3:-}"
key="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"
root="$(cd "$(dirname "$0")/.." && pwd)"
printf '%s' "$version" | grep -Eq '^[0-9]+\.[0-9]+\.[0-9]+$' || { echo "build-package: version must be MAJOR.MINOR.PATCH" >&2; exit 1; }
[ -n "$key_id" ] || { echo "build-package: the signing key id is required (third argument)" >&2; exit 1; }

# One owner of the origins rule: package.sh. Refusing here keeps a bad list from starting a container at all.
sh "$root/scripts/package.sh" --check-origins

rm -rf "$root/out" && mkdir -p "$root/out/innovayse-sites" "$root/dist"
docker volume create hp-plugin-nuget >/dev/null
# A new volume is root-owned; the build runs as the caller.
timeout 120 docker run --rm -v hp-plugin-nuget:/n alpine chown "$(id -u):$(id -g)" /n
timeout 1200 docker run --rm --memory 4g --cpus 2 -u "$(id -u):$(id -g)" -e HOME=/tmp \
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e MALLOC_ARENA_MAX=2 -e PREVIEW_ORIGINS -e NUGET_PACKAGES=/tmp/.nuget \
  -v hp-plugin-nuget:/tmp/.nuget -v "$root":/w -v "$key":/keys/signing.pem:ro -w /w \
  mcr.microsoft.com/dotnet/sdk:9.0 sh -eu -c "
    dotnet publish src/Innovayse.Hostpanel.Plugins.Sites -c Release -o out/publish -m:1 -p:Version=$version -p:InformationalVersion=$version -v q -nologo
    rmdir out/innovayse-sites
    sh scripts/package.sh $version out/publish out/innovayse-sites
    sh scripts/sign-package.sh out/innovayse-sites /keys/signing.pem '$key_id'
    pwsh -NoProfile -Command \"[IO.Compression.ZipFile]::CreateFromDirectory('out/innovayse-sites', 'dist/innovayse-sites-$version.zip')\"
  "
(cd "$root/dist" && sha256sum "innovayse-sites-$version.zip" > "innovayse-sites-$version.zip.sha256")
echo "build-package: $root/dist/innovayse-sites-$version.zip"
