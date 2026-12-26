#!/bin/sh
# Pins proptastic's contract, contract/v1.json in proptastic/proptastic, at a commit: copies the
# file as it is at that commit to contract/v1.json here, and writes contract/pin.json with the
# commit, its committer date and the copy's SHA-256, beside the schemas of the files the library
# writes and the shrink traces the tests read, each trace's SHA-256 in the pin too. The C# edition has no bindings in the
# contract yet, so the scripts that check an edition's adoption aren't copied until it does. tests/Proptastic.Tests/Contract reads the contract, and its
# pin test checks the copy is the file the pin names.
#
#   scripts/pin-contract.sh [<commit or branch>]   # proptastic main when not given
#
# The copies are kept here, not fetched by the tests, so a build reads the contract it was pinned
# to, offline. It needs gh, signed in.
set -eu
cd "$(dirname "$0")/.."
ref=${1:-main}
repo=proptastic/proptastic
path=contract/v1.json
commit=$(gh api "repos/$repo/commits/$ref" --jq .sha)
date=$(gh api "repos/$repo/commits/$commit" --jq .commit.committer.date)
fetch() {
  gh api -H 'Accept: application/vnd.github.raw' "repos/$repo/contents/$1?ref=$commit" > "$2"
}
sum() {
  if command -v sha256sum > /dev/null; then
    sha256sum "$1" | cut -d ' ' -f 1
  else
    shasum -a 256 "$1" | cut -d ' ' -f 1
  fi
}
fetch "$path" contract/v1.json
# The schemas of the files the library writes, byte for byte: the tests hold each copy to the
# SHA-256 the contract's schemas section gives it, and what the library writes to the copy.
for schema in events manifest; do
  mkdir -p "contract/schemas/$schema"
  fetch "contract/schemas/$schema/v1.json" "contract/schemas/$schema/v1.json"
done
# The shrink traces the tests read, from Java's test resources, each with its SHA-256, until the
# contract carries them (decisions 193, 202, 203, 204 and the turns): the files already in the
# folder are the ones copied, so a trace is added by adding its file and pinning again.
traces=src/test/resources/io/proptastic/traces
kept=tests/Proptastic.Tests/Shrink/Traces
sums=
for file in "$kept"/*.txt; do
  name=$(basename "$file")
  fetch "$traces/$name" "$file"
  sums="$sums${sums:+,
}    \"$name\": \"$(sum "$file")\""
done
printf '{\n  "repository": "https://github.com/%s",\n  "path": "%s",\n  "commit": "%s",\n  "date": "%s",\n  "sha256": "%s",\n  "traces": {\n    "path": "%s",\n    "sha256": {\n%s\n    }\n  }\n}\n' \
  "$repo" "$path" "$commit" "$date" "$(sum contract/v1.json)" "$traces" "$(printf '%s' "$sums" | sed 's/^/  /')" > contract/pin.json
echo "pin-contract: $path at ${commit%"${commit#???????}"} ($date)"
