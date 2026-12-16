#!/usr/bin/env bash
# Puts a new OpenRPA.ActivitySDK.zip (from a release or an internal build) into ./sdk for the portal.
#   ./update-sdk.sh OpenRPA.ActivitySDK.zip
set -euo pipefail
cd "$(dirname "$0")"
zip="$(realpath "$1")"
rm -rf sdk.new && mkdir sdk.new
python3 ../activity-sdk/extract-zip.py "$zip" sdk.new
[ -f sdk.new/build.sh ] && [ -d sdk.new/lib ] || { echo "not an Activity SDK zip" >&2; rm -rf sdk.new; exit 1; }
chmod +x sdk.new/build.sh
rm -rf sdk.old; [ -d sdk ] && mv sdk sdk.old; mv sdk.new sdk
echo "SDK updated: $(ls sdk/lib | wc -l) reference DLLs. Builds from now on use it (no restart needed)."
