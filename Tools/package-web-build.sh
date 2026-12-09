#!/usr/bin/env bash
# Packs a simulation's web build (Builds/<Name>Web/, made by menu <Name> → Build web version or SimBuild) into
# Builds/<Name>Web.zip for a GitHub release of this repo. The learning module downloads the release named in its
# sim.version (tools/fetch-sim.sh there, also used by its deploy).
#
#   Tools/package-web-build.sh Precession
#
# Then: commit, tag (<name>-sim-vX.Y.Z, e.g. precession-sim-v1.5.0), push the tag, create the release on GitHub for
# that tag and attach Builds/<Name>Web.zip (the module's fetch-sim.sh expects exactly this file name).
set -euo pipefail

NAME=${1:?usage: Tools/package-web-build.sh <Name>   (e.g. Precession)}
cd "$(dirname "$0")/.."
BUILD=Builds/${NAME}Web

# a module build has the template's bridge: it listens for the page's commands (postMessage)
if [ ! -f "$BUILD/Build/${NAME}Web.loader.js" ] || ! grep -q "addEventListener(\"message\"" "$BUILD/index.html"; then
    echo "$BUILD is missing or not a module build with the bridge." >&2
    exit 1
fi

rm -f "Builds/${NAME}Web.zip"
(cd "$BUILD" && zip -qr "../${NAME}Web.zip" .)               # files at the zip's root
echo "Builds/${NAME}Web.zip ($(du -h "Builds/${NAME}Web.zip" | cut -f1)), built $(date -r "$BUILD/Build/${NAME}Web.wasm.unityweb" '+%Y-%m-%d %H:%M')"
