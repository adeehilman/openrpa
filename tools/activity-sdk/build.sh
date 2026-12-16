#!/usr/bin/env bash
# Builds one activity package (a folder of .cs files) into a .nupkg with the Activity SDK.
# Used by developers on Linux/WSL, by CI and by the Package Portal.
#   build.sh <package folder> <version> [output folder]
# The package id is the folder name, e.g. Company.Activities.Http.
# Only *.cs files (any depth) are taken from the folder; project files and scripts in it are ignored.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
src="$(cd "$1" && pwd)"
version="$2"
out="$(mkdir -p "${3:-$here/out}" && cd "${3:-$here/out}" && pwd)"
id="$(basename "$src")"
lib="${SDK_LIB:-$here/lib}"

if ! [[ "$id" =~ ^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+$ ]]; then
  echo "error: package folder name '$id' must look like Company.Activities.Name" >&2; exit 2
fi
if ! [[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
  echo "error: version '$version' must look like 1.0.0" >&2; exit 2
fi
[ -d "$lib" ] || { echo "error: SDK lib folder $lib not found" >&2; exit 2; }

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir -p "$work/$id"
cp "$here/template/Package.csproj" "$work/$id/$id.csproj"
( cd "$src" && find . -type f -name '*.cs' -print0 | while IFS= read -r -d '' f; do mkdir -p "$work/$id/$(dirname "$f")"; cp "$f" "$work/$id/$f"; done )
[ -f "$src/README.md" ] && cp "$src/README.md" "$work/$id/README.md"
count=$(find "$work/$id" -name '*.cs' | wc -l)
[ "$count" -gt 0 ] || { echo "error: no .cs files in $src" >&2; exit 2; }
echo "Building $id $version ($count .cs files)"

dotnet pack "$work/$id/$id.csproj" -c Release -nologo -v:minimal \
  -p:PackageId="$id" -p:Version="$version" -p:SdkLib="$lib" -o "$out"
echo "Package: $out/$id.$version.nupkg"
