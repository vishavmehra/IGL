#!/usr/bin/env bash
# Downloads the Vosk small English model into game/models/ and verifies it.
# Usage: tools/fetch_model.sh [destination-folder]
# Resumes a dropped download; does nothing if the model is already there.
set -euo pipefail

name="vosk-model-small-en-us-0.15"
url="https://alphacephei.com/vosk/models/$name.zip"
# Pinned from our own first download (2026-12), NOT from a vendor-published hash:
# alphacephei.com/vosk/models lists no checksum.
sha256="30f26242c4eb449f948e42cb302dd7a686cb29a3423a8367f99ff41780942498"
size=41205931

dest="${1:-$(dirname "$0")/../game/models}"
mkdir -p "$dest"
touch "$dest/.gdignore" # stops Godot from importing the model files

model="$dest/$name"
if [ -d "$model" ]; then echo "Model already present: $model"; exit 0; fi

part="$dest/$name.zip.part"
verify() {
  [ -f "$part" ] || return 1
  local got
  if command -v sha256sum >/dev/null; then got=$(sha256sum < "$part"); else got=$(shasum -a 256 < "$part"); fi
  [ "${got%% *}" = "$sha256" ]
}

for try in $(seq 1 20); do
  verify && break
  # A full-size file with the wrong hash cannot be resumed: start over.
  if [ -f "$part" ] && [ "$(wc -c < "$part")" -ge "$size" ]; then rm -f "$part"; fi
  echo "Downloading (attempt $try of 20)..."
  curl --location --fail --continue-at - --connect-timeout 30 --speed-limit 1000 --speed-time 60 \
    --output "$part" "$url" || sleep 3
done
verify || { echo "Download failed or SHA-256 mismatch. Run again to resume." >&2; exit 1; }

# Extract beside the target, then rename, so a half-extracted model never looks complete.
staging="$dest/$name.extracting"
rm -rf "$staging"
unzip -q "$part" -d "$staging"
mv "$staging/$name" "$model"
rm -rf "$staging" "$part"
echo "Model ready: $model"
