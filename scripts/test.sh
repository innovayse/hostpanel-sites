#!/bin/sh
# Runs the plugin's tests in a throwaway SDK container, one project at a time, never on the host.
# Usage: scripts/test.sh [extra dotnet test arguments, e.g. --filter "FullyQualifiedName~OwnerRefTests"]
set -eu
root="$(cd "$(dirname "$0")/.." && pwd)"
docker volume create hp-plugin-nuget >/dev/null
# A new volume is root-owned; the build runs as the caller.
timeout 120 docker run --rm -v hp-plugin-nuget:/n alpine chown "$(id -u):$(id -g)" /n
timeout 1200 docker run --rm --memory 4g --cpus 2 -u "$(id -u):$(id -g)" -e HOME=/tmp \
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e MALLOC_ARENA_MAX=2 -e NUGET_PACKAGES=/tmp/.nuget \
  -v hp-plugin-nuget:/tmp/.nuget -v "$root":/w -w /w \
  mcr.microsoft.com/dotnet/sdk:9.0 \
  dotnet test tests/Innovayse.Hostpanel.Plugins.Sites.Tests -m:1 "$@" -- xUnit.MaxParallelThreads=1
