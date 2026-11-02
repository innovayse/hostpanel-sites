#!/bin/sh
# Signs an assembled plugin folder the way the host verifies it: Ed25519 over one "sha256  path" line per file
# (paths with /, byte order, plugin.sig left out), written to plugin.sig as {"publicKey","signature"}, both base64.
# Usage: sign-package.sh <package-folder> <ed25519-private-key.pem>     Needs OpenSSL 3.
set -eu
dir="$1"
key="$2"
payload="$(mktemp)"
trap 'rm -f "$payload"' EXIT
rm -f "$dir/plugin.sig"
(
  cd "$dir"
  LC_ALL=C find . -type f | sed 's|^\./||' | LC_ALL=C sort | while IFS= read -r file; do
    printf '%s  %s\n' "$(sha256sum "$file" | cut -d' ' -f1)" "$file"
  done
) > "$payload"
signature="$(openssl pkeyutl -sign -rawin -inkey "$key" -in "$payload" | base64 | tr -d '\n')"
public_key="$(openssl pkey -in "$key" -pubout -outform DER | tail -c 32 | base64 | tr -d '\n')"
printf '{"publicKey":"%s","signature":"%s"}\n' "$public_key" "$signature" > "$dir/plugin.sig"
