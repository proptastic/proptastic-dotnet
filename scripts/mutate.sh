#!/bin/sh
# Mutation tests Proptastic.Zones with Stryker.NET, pinned below, against the
# library's tests, and writes its report to artifacts/mutation: which changes to the code the
# tests catch, and which they don't. It runs on the Microsoft Testing Platform, with coverage per
# test, on four cores (tests/Proptastic.Tests/stryker-zones.json). No score fails it yet; the
# nightly mutation workflow runs it, never a pull request, as it takes about ten minutes.
#
# The rest of the library isn't run: of its 16,939 mutants, 2,402 don't compile, and per-test
# coverage of its tests doesn't finish on MTP, so each mutant would run every test. F# isn't
# supported by Stryker.NET at all.
set -eu
cd "$(dirname "$0")/.."
# installed into the build's own folder, not dotnet-tools.json, so a pull request's tool restore
# doesn't fetch what only this runs
stryker=5.2.0
tools=artifacts/tools/stryker-$stryker
[ -x "$tools/dotnet-stryker" ] || dotnet tool install dotnet-stryker --version "$stryker" --tool-path "$tools" > /dev/null
dotnet build src/Proptastic.Generators -m:4 > /dev/null
rm -rf artifacts/mutation
cd tests/Proptastic.Tests
"../../$tools/dotnet-stryker" --config-file stryker-zones.json --output ../../artifacts/mutation "$@"
