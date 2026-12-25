#!/bin/sh
# Builds the API reference from the public API's /// doc comments with DocFX, pinned as a local
# tool (dotnet-tools.json), into artifacts/reference. Any warning fails it, as every warning fails
# the build (AGENTS.md, rule 1). It only builds: publishing it is a release's.
set -eu
root=$(cd "$(dirname "$0")/.." && pwd)
cd "$root"
dotnet tool restore >/dev/null
dotnet docfx docs/reference/docfx.json --warningsAsErrors
