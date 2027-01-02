#!/bin/sh
# Packs every package of the library into a scratch folder and checks each holds what NuGet's
# readers expect: its id, the project as its author, the licence, project and repository URLs
# with the commit SourceLink points at, the README, tags, and a symbols package beside it. It never
# publishes: pushing a package is a release's.
#
#   scripts/package.sh          pack and check
#   scripts/package.sh <dir>    the same, keeping the packages in <dir>, which must be empty or new
set -eu
root=$(cd "$(dirname "$0")/.." && pwd)
if [ "$#" -gt 0 ]; then
  mkdir -p "$1"
  out=$(cd "$1" && pwd)
  [ -z "$(ls -A "$out")" ] || { echo "package: $out isn't empty" >&2; exit 2; }
  log=$(mktemp)
  trap 'rm -f "$log"' EXIT
else
  out=$(mktemp -d)
  log=$out/pack.log
  trap 'rm -rf "$out"' EXIT
fi
cd "$root"
dotnet pack Proptastic.slnx -c Release -m:4 -o "$out" -p:CI=true >"$log" 2>&1 || {
  cat "$log" >&2
  exit 1
}
failed=0
fail() {
  echo "package: $1" >&2
  failed=1
}
for id in Proptastic Proptastic.Sync Proptastic.Zones Proptastic.FSharp Proptastic.FSharp.Zones; do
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
# Unity compiles against .NET Standard 2.1, so the library, Sync, Zones and the F# packages carry a
# build for it beside .NET 10's.
for id in Proptastic Proptastic.Sync Proptastic.Zones Proptastic.FSharp Proptastic.FSharp.Zones; do
  package=$(ls "$out"/"$id".[0-9]*.nupkg 2>/dev/null | head -n 1)
  for target in net10.0 netstandard2.1; do
    unzip -l "$package" | grep -q " lib/$target/$id.dll\$" || fail "$id: no lib/$target/$id.dll"
  done
done
# A package reference brings what a project reference can't: the step builder as an analyzer, the
# build step that rewrites plain code for steps on threads, and proptastic-cover, which it runs,
# with Mono.Cecil and the notice its licence asks to go with it. The build step goes under each
# framework the library is built for, never at buildTransitive's root, which NuGet counts as
# fitting any framework, so a framework the library lacks gets NU1202.
package=$(ls "$out"/Proptastic.[0-9]*.nupkg 2>/dev/null | head -n 1)
contents=$(unzip -Z1 "$package")
for path in analyzers/dotnet/cs/Proptastic.Generators.dll buildTransitive/net10.0/Proptastic.targets \
  buildTransitive/netstandard2.1/Proptastic.targets tools/cover/proptastic-cover.dll \
  tools/cover/proptastic-cover.runtimeconfig.json tools/cover/proptastic-cover.deps.json tools/cover/Mono.Cecil.dll \
  tools/cover/THIRD-PARTY-NOTICES.txt; do
  printf '%s\n' "$contents" | grep -qxF "$path" || fail "Proptastic: no $path"
done
printf '%s\n' "$contents" | grep -q '^buildTransitive/[^/]*$' && fail "Proptastic: a build step at buildTransitive's root, which fits any framework"
# NuGet shows the README on its own, so a link in it must be absolute.
if grep -nE '\]\((\.|[A-Za-z0-9_-]+(/|\.md|\)))' README.md | grep -vE '\]\((https?:|#)'; then
  fail "README.md: a relative link, which NuGet's page can't follow; make it absolute"
fi
[ "$failed" -eq 0 ] && echo "package: Proptastic, Proptastic.Sync, Proptastic.Zones, Proptastic.FSharp and Proptastic.FSharp.Zones hold what NuGet expects"
exit $failed
