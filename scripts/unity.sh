#!/bin/sh
# The Unity package, unity/io.proptastic, and the Unity project that tests it, unity/tests.
#
#   scripts/unity.sh package            build the .NET Standard 2.1 library, the step builder and
#                                       the switch points' rewrite into the package's Plugins,
#                                       and Zones with NodaTime into io.proptastic.zones's
#   scripts/unity.sh test <unity> [dir] run the project's EditMode tests in <unity> (the editor's
#                                       executable) in batch mode; results in unity/tests/results
#   scripts/unity.sh player <unity> [dir]  build a Windows player with IL2CPP that runs the same
#                                       tests, and run it
#   scripts/unity.sh tarballs <version> [dir]  build the packages, then pack each as the tarball
#                                       Unity's "Install package from tarball" takes,
#                                       io.proptastic-<version>.tgz and
#                                       io.proptastic.zones-<version>.tgz, into [dir] (artifacts/unity)
#
# Unity won't open a project on a case-sensitive file system, as WSL's and most Linux ones are, so
# the project runs from a copy in [dir], on Windows by default the user's temporary folder. Batch
# mode needs a Unity licence activated on the machine; this script never signs in.
set -eu
root=$(cd "$(dirname "$0")/.." && pwd)
package="$root/unity/io.proptastic"
zones="$root/unity/io.proptastic.zones"
project="$root/unity/tests"

build() {
  cd "$root"
  dotnet build src/Proptastic -c Release -f netstandard2.1 -m:4 -v q -nologo
  dotnet build src/Proptastic.Generators -c Release -m:4 -v q -nologo
  cp src/Proptastic/bin/Release/netstandard2.1/Proptastic.dll \
    src/Proptastic/bin/Release/netstandard2.1/Proptastic.Sync.dll "$package/Plugins/"
  cp src/Proptastic.Generators/bin/Release/netstandard2.0/Proptastic.Generators.dll "$package/Plugins/Analyzers/"
  # the rewrite the package's post-processor, Unity.Proptastic.CodeGen, gives the editor's
  # compiles switch points with
  dotnet build src/Proptastic.Unity -c Release -m:4 -v q -nologo
  cp src/Proptastic.Unity/bin/Release/netstandard2.1/Proptastic.Unity.dll "$package/Plugins/Editor/"
  # io.proptastic.zones: Zones, and the NodaTime it draws, by NodaTime's own .NET Standard build
  dotnet build src/Proptastic.Zones -c Release -f netstandard2.1 -m:4 -v q -nologo
  cp src/Proptastic.Zones/bin/Release/netstandard2.1/Proptastic.Zones.dll "$zones/Plugins/"
  # the NodaTime Zones' build restored, as its lock file holds it: Directory.Packages.props gives
  # only a minimum
  noda=$(grep -A3 '"NodaTime"' src/Proptastic.Zones/packages.lock.json | sed -n 's/.*"resolved": "\(.*\)".*/\1/p' | head -n 1)
  [ -n "$noda" ] || { echo "unity: no NodaTime in src/Proptastic.Zones/packages.lock.json" >&2; exit 1; }
  cp "${NUGET_PACKAGES:-$HOME/.nuget/packages}/nodatime/$noda/lib/netstandard2.0/NodaTime.dll" "$zones/Plugins/"
  # NodaTime's licence and notice, from its repository at the tag of that version, which the
  # package redistributes beside it (Apache License 2.0, section 4)
  mkdir -p "$zones/Plugins/NodaTime"
  cp unity/third-party/NodaTime/LICENSE.txt unity/third-party/NodaTime/NOTICE.txt "$zones/Plugins/NodaTime/"
  # what the tests share with the library's own: the transcript's properties, and what they and
  # the conformance scenarios are held to, in StreamingAssets, where a player finds them too
  tests="$project/Assets/Tests"
  mkdir -p "$tests/EditMode/Shared" "$project/Assets/StreamingAssets/Proptastic"
  cp tests/Proptastic.Tests/Builds/Transcript.cs "$tests/EditMode/Shared/"
  cp tests/Proptastic.Tests/Builds/transcript.txt contract/v1.json "$project/Assets/StreamingAssets/Proptastic/"
  # what the docs show the guide's property print, which its test holds a run to
  mkdir -p "$project/Assets/StreamingAssets/Proptastic/captures"
  cp "$project"/captures/*.txt "$project/Assets/StreamingAssets/Proptastic/captures/"
  # the player's tests are the editor's, in an assembly a player is built with
  find "$tests/Player" -name '*.cs' -delete
  (cd "$tests/EditMode" && find . -name '*.cs' -exec cp --parents {} "$tests/Player/" \;)
}

# Runs the project's tests on <platform>, EditMode or a player's build target, from the copy in
# [dir]: results in unity/tests/results.
run() {
  editor=$1 platform=$2
  build
  dir=$(copied "${3:-}")
  mkdir -p "$project/results"
  rm -rf "$dir/tests/results.xml" "$dir/tests/transcript-unity.txt" "$dir/tests/captured"
  status=0
  # Debug code, as the editor compiles it by default: batch mode compiles Release, where Mono
  # gives a throw the line of the block's end, and the failure's ↳ line is lost
  "$editor" -batchmode -nographics -debugCodeOptimization -projectPath "$(windows "$dir/tests")" \
    -runTests -testPlatform "$platform" \
    -testResults "$(windows "$dir/tests/results.xml")" -logFile "$(windows "$dir/tests/editor.log")" || status=$?
  cp "$dir/tests/results.xml" "$project/results/$platform.xml" 2>/dev/null || true
  cp "$dir/tests/editor.log" "$project/results/$platform.log" 2>/dev/null || true
  [ -f "$dir/tests/transcript-unity.txt" ] && cp "$dir/tests/transcript-unity.txt" "$project/results/"
  [ -d "$dir/tests/captured" ] && cp -r "$dir/tests/captured" "$project/results/"
  grep -o '<test-run [^>]*' "$project/results/$platform.xml" 2>/dev/null | grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' || true
  exit $status
}

# A copy of unity/ in a folder Unity will open, its path as the editor reads it.
copied() {
  dir=${1:-}
  if [ -z "$dir" ]; then
    command -v wslpath >/dev/null || { echo "unity: say where to copy the project, on a case-insensitive file system" >&2; exit 1; }
    dir="$(wslpath "$(cmd.exe /c 'echo %TEMP%' 2>/dev/null | tr -d '\r')")/proptastic-unity"
  fi
  mkdir -p "$dir"
  rsync -a --delete --exclude Library --exclude Temp --exclude Logs --exclude results "$root/unity/" "$dir/"
  echo "$dir"
}

# Packs each package as npm does, its files under package/, into [dir]: what a release attaches.
# It refuses a version the packages' package.json files don't both name.
tarballs() {
  version=$1 out=${2:-$root/artifacts/unity}
  for named in "$package/package.json" "$zones/package.json"; do
    grep -q "\"version\": \"$version\"" "$named" || { echo "unity: $named isn't version $version" >&2; exit 1; }
  done
  grep -q "\"io.proptastic\": \"$version\"" "$zones/package.json" || { echo "unity: io.proptastic.zones doesn't depend on io.proptastic $version" >&2; exit 1; }
  build
  mkdir -p "$out"
  for each in "$package" "$zones"; do
    staging=$(mktemp -d)
    mkdir "$staging/package"
    cp -R "$each/." "$staging/package/"
    name=$(basename "$each")-$version.tgz
    tar -czf "$out/$name" -C "$staging" package
    rm -rf "$staging"
    echo "$out/$name"
  done
}

windows() { if command -v wslpath >/dev/null; then wslpath -w "$1"; else echo "$1"; fi; }

case "${1:-}" in
  package)
    build
    ;;
  test)
    run "$2" EditMode "${3:-}"
    ;;
  player)
    run "$2" StandaloneWindows64 "${3:-}"
    ;;
  tarballs)
    [ -n "${2:-}" ] || { echo "unity: name the version: scripts/unity.sh tarballs X.Y.Z" >&2; exit 2; }
    tarballs "$2" "${3:-}"
    ;;
  *)
    sed -n '2,19p' "$0" >&2
    exit 2
    ;;
esac
