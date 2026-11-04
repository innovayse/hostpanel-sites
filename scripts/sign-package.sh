#!/bin/sh
# Signs an assembled plugin folder the way the host verifies it (hostpanel PluginSignaturePayload, format v1):
# Ed25519 over the UTF-8 text "innovayse-plugin-signature-v1\n" "key <keyId>\n" and one "<sha256> <path>\n" line per
# file (paths with /, ordinal order, plugin.sig left out), written to plugin.sig as {"keyId","signature"} (base64).
# Usage: sign-package.sh <package-folder> <private-key-file> <key-id>
#        The key file is either an Ed25519 PEM (openssl genpkey -algorithm ed25519) or the base64 of the 32-byte raw
#        private key, the format hostpanel's PluginSigner keygen writes.
# Needs: OpenSSL 3, sha256sum, base64.
set -eu
dir="$1"
key="$2"
key_id="$3"
# The host's TrustedKeyId rule; anything else could never be trusted.
if ! printf '%s' "$key_id" | grep -Eq '^[a-z0-9][a-z0-9._-]{0,63}$'; then
  echo "sign-package: key id must match [a-z0-9][a-z0-9._-]{0,63}" >&2
  exit 1
fi
[ -f "$dir/plugin.json" ] || { echo "sign-package: $dir holds no plugin.json: sign the folder that will be zipped" >&2; exit 1; }

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
payload="$work/payload"
pem="$work/key.pem"
if grep -q -- '-----BEGIN' "$key"; then
  cp "$key" "$pem"
else
  # A raw 32-byte seed becomes a PKCS#8 PEM: the fixed Ed25519 PrivateKeyInfo prefix, then the seed.
  { printf '\060\056\002\001\000\060\005\006\003\053\145\160\004\042\004\040'; tr -d ' \r\n' < "$key" | base64 -d; } > "$work/key.der"
  [ "$(wc -c < "$work/key.der")" -eq 48 ] || { echo "sign-package: the key file is neither a PEM nor 32 bytes of base64" >&2; exit 1; }
  openssl pkey -inform DER -in "$work/key.der" -out "$pem"
fi
chmod 600 "$pem"

rm -f "$dir/plugin.sig"
# The payload is one line per file: a name holding a newline or another control character could forge or split a line.
if [ -n "$(LC_ALL=C find "$dir" -name '*[[:cntrl:]]*')" ]; then
  echo "sign-package: a file name in the package holds a control character and cannot be signed" >&2
  exit 1
fi
# A link has a target outside what the hash covers: the host refuses to sign or load one, so refuse it here too.
if [ -n "$(find "$dir" -type l)" ]; then
  echo "sign-package: the package holds a symbolic link and cannot be signed" >&2
  exit 1
fi
{
  printf 'innovayse-plugin-signature-v1\n'
  printf 'key %s\n' "$key_id"
  (
    cd "$dir"
    LC_ALL=C find . -type f | sed 's|^\./||' | LC_ALL=C sort | while IFS= read -r file; do
      printf '%s %s\n' "$(sha256sum "$file" | cut -d' ' -f1)" "$file"
    done
  )
} > "$payload"
signature="$(openssl pkeyutl -sign -rawin -inkey "$pem" -in "$payload" | base64 | tr -d '\n')"
printf '{"keyId":"%s","signature":"%s"}\n' "$key_id" "$signature" > "$dir/plugin.sig"
# The public half, as the host's PluginSigning:OperatorKeys / MaintainerKeys entry takes it (base64 of 32 bytes).
echo "sign-package: signed with key '$key_id', public key $(openssl pkey -in "$pem" -pubout -outform DER | tail -c 32 | base64 | tr -d '\n')" >&2
