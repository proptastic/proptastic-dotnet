#!/bin/sh
# Measures how much of src the library's tests cover, C# and F#, line and branch, and writes the
# report into artifacts/coverage, index.html the way in:
#
#   sh scripts/coverage.sh          # the report and its summary
#   sh scripts/coverage.sh check    # the same, failing where either is below its floor
#
# The tests run under Microsoft Testing Platform's own coverage extension, which measures the
# assemblies tests/coverage.config names; ReportGenerator, a local tool (dotnet-tools.json), puts
# the test projects' reports together. CI runs `check` on Linux, where every test runs.
#
# The floors are where the code was when they were set, rounded down to a whole percent (AGENTS.md,
# rule 4). Never lower one to pass (rule 5): cover what moved it, and raise it as the code gets
# there. The targets are where the floors are headed.
set -eu
line_floor=88
branch_floor=81
root=$(cd "$(dirname "$0")/.." && pwd)
cd "$root"
out=artifacts/coverage
rm -rf "$out"
dotnet tool restore >/dev/null
# the step builder first, as the tests compile with it and a fresh clone hasn't built it
dotnet build src/Proptastic.Generators -m:12 -v q
dotnet test --solution Proptastic.Library.slnf --coverage --coverage-output-format cobertura \
  --coverage-settings "$root/tests/coverage.config" --results-directory "$root/$out/raw"
dotnet reportgenerator "-reports:$out/raw/*.cobertura.xml" "-targetdir:$out" \
  "-reporttypes:Html;TextSummary;JsonSummary" -verbosity:Warning
sed -n '/^Summary/,/^$/p' "$out/Summary.txt"
echo "coverage: the report is $out/index.html"
[ "${1:-}" = check ] || exit 0

# Summary.json's percentages, "linecoverage": 84.8 and "branchcoverage": 79.3, each to one place
measured() {
  sed -n "s/^ *\"$1\": *\([0-9.]*\),*$/\1/p" "$out/Summary.json" | head -n 1
}
below=0
for kind in line branch; do
  eval "floor=\$${kind}_floor"
  percent=$(measured "${kind}coverage")
  if [ -z "$percent" ]; then
    echo "coverage: $out/Summary.json gives no ${kind}coverage" >&2
    exit 2
  fi
  if awk -v percent="$percent" -v floor="$floor" 'BEGIN { exit !(percent < floor) }'; then
    echo "coverage: $kind coverage is $percent%, below its floor of $floor%: cover what moved it" >&2
    below=1
  else
    echo "coverage: $kind coverage is $percent%, at or above its floor of $floor%"
  fi
done
exit $below
