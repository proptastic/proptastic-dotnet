#!/bin/sh
# Lists each package with a known vulnerability, direct or transitive, of any severity, in every
# project: the solution's, the library, its tests and the docs, and each framework sample's, a
# build of its own that takes none of the repository's settings. It fails if there's one.
#
#   sh scripts/audit.sh
#
# A restore in the solution already fails on one, as NuGet's audit warns of it and every warning
# is an error (Directory.Build.props); this says which, in one place, and covers the samples. The
# advisories are GitHub's, which nuget.org serves, so a new one fails a commit that passed before.
set -eu
cd "$(dirname "$0")/.."
found=0
for target in Proptastic.slnx samples/frameworks/*/*.?sproj; do
  report=$(dotnet list "$target" package --vulnerable --include-transitive)
  if printf '%s\n' "$report" | grep -q 'has the following vulnerable packages'; then
    printf '%s\n' "$report" | sed -n '/has the following vulnerable packages/,/^$/p'
    found=1
  fi
done
if [ "$found" -ne 0 ]; then
  echo 'audit: a package above has a known vulnerability: update it, or the package that brings it' >&2
  exit 1
fi
echo 'audit: no package has a known vulnerability'
