#!/bin/sh
# Installs a built plugin package into a hostpanel dev API, restarts the plugins and waits until innovayse-sites is
# loaded with a valid signature. Fails loudly otherwise.
# Usage: install-dev.sh <dist/innovayse-sites-<version>.zip>
# Env:   HP_ADMIN_API (default http://localhost:5149), HP_ADMIN_TOKEN_FILE (an admin bearer token)
set -eu
zip="$1"
api="${HP_ADMIN_API:-http://localhost:5149}"
token="$(cat "${HP_ADMIN_TOKEN_FILE:?HP_ADMIN_TOKEN_FILE must name a file holding an admin token}")"

curl -fsS --max-time 60 -H "Authorization: Bearer $token" -F "file=@$zip;type=application/zip" "$api/api/admin/plugins/install" >/dev/null
curl -fsS --max-time 60 -X POST -H "Authorization: Bearer $token" "$api/api/admin/plugins/restart" >/dev/null || true

if ! timeout 180 sh -c "until curl -fsS --max-time 10 -H 'Authorization: Bearer $token' '$api/api/admin/plugins' 2>/dev/null \
    | grep -q '\"id\":\"innovayse-sites\"[^}]*\"isLoaded\":true'; do sleep 3; done"; then
  echo "install-dev: innovayse-sites did not load within 180 s; read the API log for the refusal" >&2
  exit 1
fi

curl -fsS --max-time 30 -H "Authorization: Bearer $token" "$api/api/admin/plugins" \
  | grep -o '"id":"innovayse-sites"[^}]*}' | head -1
echo "install-dev: innovayse-sites loaded"
