#!/bin/sh
# Packs every package of the library into a scratch folder and checks each holds what NuGet's
# readers expect: its id, the project as its author, the licence, project and repository URLs
# with the commit SourceLink points at, the README, tags, and a symbols package beside it. It never
# publishes: pushing a package is a release's.
#
#   scripts/package.sh    pack and check
set -eu
root=$(cd "$(dirname "$0")/.." && pwd)
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
cd "$root"
dotnet pack Proptastic.slnx -c Release -m:4 -o "$out" -p:CI=true >"$out/pack.log" 2>&1 || {
  cat "$out/pack.log" >&2
  exit 1
}
failed=0
fail() {
  echo "package: $1" >&2
  failed=1
}
for id in Proptastic Proptastic.Zones Proptastic.FSharp; do
  package=$(ls "$out"/"$id".[0-9]*.nupkg 2>/dev/null | head -n 1)
  [ -n "$package" ] || { fail "$id: no package"; continue; }
  nuspec=$(unzip -p "$package" "$id.nuspec")
  for has in "<id>$id</id>" "<authors>proptastic</authors>" '<license type="expression">Apache-2.0</license>' \
    '<projectUrl>https://docs.proptastic.io/</projectUrl>' '<readme>README.md</readme>' '<description>' '<tags>' \
    '<repository type="git" url="https://github.com/proptastic/proptastic-dotnet"' ' commit="'; do
    printf '%s' "$nuspec" | grep -qF -- "$has" || fail "$id: its nuspec has no $has"
  done
  unzip -l "$package" | grep -q ' README.md$' || fail "$id: the README isn't packed"
  symbols=${package%.nupkg}.snupkg
  [ -f "$symbols" ] && unzip -l "$symbols" | grep -q "$id.pdb" || fail "$id: no symbols package with $id.pdb"
done
# Unity compiles against .NET Standard 2.1, so the library, Sync and the F# package carry a build
# for it beside .NET 10's.
for id in Proptastic Proptastic.Sync Proptastic.FSharp; do
  package=$(ls "$out"/"$id".[0-9]*.nupkg 2>/dev/null | head -n 1)
  for target in net10.0 netstandard2.1; do
    unzip -l "$package" | grep -q " lib/$target/$id.dll\$" || fail "$id: no lib/$target/$id.dll"
  done
done
# NuGet shows the README on its own, so a link in it must be absolute.
if grep -nE '\]\((\.|[A-Za-z0-9_-]+(/|\.md|\)))' README.md | grep -vE '\]\((https?:|#)'; then
  fail "README.md: a relative link, which NuGet's page can't follow; make it absolute"
fi
[ "$failed" -eq 0 ] && echo "package: Proptastic, Proptastic.Zones and Proptastic.FSharp hold what NuGet expects"
exit $failed
