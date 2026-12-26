#!/bin/sh
# Lints every F# file in the repository with FSharpLint, pinned in dotnet-tools.json, by the rules
# fsharplint.json sets: AGENTS.md's rule 16 among them. It prints each warning, and fails if any.
#
# Each folder is linted as files, not as a project: that reads the same rules without restoring
# and loading every project, and a folder's own files leave out the build output in obj/, which
# FSharpLint's ignoreFiles doesn't apply to files given by a wildcard. Four folders at a time.
set -eu
cd "$(dirname "$0")/.."
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
dotnet tool restore > /dev/null
status=0
git ls-files '*.fs' | xargs -n 1 dirname | sort -u > "$out/folders"
# shellcheck disable=SC2016 # the inner shell expands $1 and $2, each folder and the output folder
xargs -P 4 -I '{}' sh -c '
  log="$2/$(printf "%s" "$1" | tr / _).log"
  dotnet fsharplint lint --lint-config fsharplint.json --file-type wildcard "$1/*.fs" > "$log" 2>&1 || echo "$1" >> "$log.failed"
' sh '{}' "$out" < "$out/folders" || true
for failed in "$out"/*.failed; do
  [ -e "$failed" ] || continue
  status=1
  # each warning as path:line:column: message (rule), the path the repository's
  awk -v root="$PWD/" '
    /^========== Linting / { file = $3; sub(root, "", file) }
    /^Error on line / { at = $4 ":" ($8 + 1); said = previous }
    /^See https/ { rule = $2; sub(/.*\//, "", rule); sub(/\.html$/, "", rule); print file ":" at ": " said " (" rule ")" }
    { previous = $0 }
  ' "${failed%.failed}"
done
[ "$status" = 0 ] && echo "fsharplint: $(wc -l < "$out/folders" | tr -d ' ') folders, no warnings"
exit "$status"
