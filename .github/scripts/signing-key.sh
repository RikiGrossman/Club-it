#!/usr/bin/env bash
# Prepares the release signing key for a build.
# The key lives in the repo only encrypted ($1). It is opened with the secret SIGNING_PASSPHRASE,
# which only the owner knows. If the encrypted key doesn't exist yet, the first build on main creates
# a new key, encrypts it and commits it, so later builds keep the same signature.
# Usage: signing-key.sh <path to .keystore.enc> <key alias>
set -euo pipefail
ENC="$1"
ALIAS="$2"
OUT="${RUNNER_TEMP:-/tmp}/release.keystore"

ON_MAIN=false
[ "${GITHUB_REF:-}" = "refs/heads/main" ] && ON_MAIN=true
# Only a pull request check may build without a signature; anything that publishes must be signed.
IS_PR=false
[ "${GITHUB_EVENT_NAME:-}" = "pull_request" ] && IS_PR=true

if [ -z "${SIGNING_PASSPHRASE:-}" ]; then
  if [ "$IS_PR" != true ]; then
    echo "::error::Missing secret SIGNING_PASSPHRASE (Settings -> Secrets and variables -> Actions)"
    exit 1
  fi
  echo "::warning::No SIGNING_PASSPHRASE here, so this build is unsigned (fine for checking a pull request)."
  exit 0
fi
if [ "${#SIGNING_PASSPHRASE}" -lt 16 ]; then
  echo "::error::SIGNING_PASSPHRASE must be at least 16 characters"
  exit 1
fi

if [ -f "$ENC" ]; then
  openssl enc -d -aes-256-cbc -pbkdf2 -iter 600000 -pass env:SIGNING_PASSPHRASE -in "$ENC" -out "$OUT"
else
  if [ "$ON_MAIN" != true ]; then
    if [ "$IS_PR" = true ]; then
      echo "::warning::No signing key yet. It is created by the first build on main, so this build is unsigned."
      exit 0
    fi
    echo "::error::No signing key yet. It is created by the first build on main."
    exit 1
  fi
  keytool -genkeypair -keystore "$OUT" -storetype PKCS12 \
    -storepass:env SIGNING_PASSPHRASE -keypass:env SIGNING_PASSPHRASE \
    -alias "$ALIAS" -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=Baktana Apps"
  openssl enc -aes-256-cbc -salt -pbkdf2 -iter 600000 -pass env:SIGNING_PASSPHRASE -in "$OUT" -out "$ENC"
  git config user.name "github-actions[bot]"
  git config user.email "41898282+github-actions[bot]@users.noreply.github.com"
  git add "$ENC"
  git commit -m "Add the encrypted release signing key"
  git push origin HEAD:main
fi

echo "SIGNING_KEYSTORE=$OUT" >> "$GITHUB_ENV"
