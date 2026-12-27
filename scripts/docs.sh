#!/bin/sh
# Builds the API reference from the public API's /// doc comments with DocFX, pinned as a local
# tool (dotnet-tools.json), into artifacts/reference. Any warning fails it, as every warning fails
# the build (AGENTS.md, rule 1). It only builds: a release's tag publishes it
# (.github/workflows/reference.yml).
set -eu
root=$(cd "$(dirname "$0")/.." && pwd)
cd "$root"
dotnet tool restore >/dev/null
# DocFX loads the source generators' Release builds, so a fresh clone, as the release workflow's,
# builds them first, or DocFX warns it can't find one
dotnet build src/Proptastic.Zones/Proptastic.Zones.csproj -c Release -m:4 -v q -p:CI=true
dotnet docfx docs/reference/docfx.json --warningsAsErrors
