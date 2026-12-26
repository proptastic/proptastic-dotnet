#!/bin/sh
# Runs the shrinking challenge's checks, in C# and in F#, from many seeds, as the editions'
# results are measured, and prints what each check's failures ended at: how many failures, how
# many ways they ended, how many at the smallest answer, the runs a shrink took on average and at
# most, and the five commonest answers. A test run checks 50 seeds; this is the full measure,
# 1,000 seeds from 1,001 unless said.
#
#   scripts/challenge.sh [seeds] [from]   # scripts/challenge.sh 1000 1001
set -eu
seeds=${1:-1000}
from=${2:-1001}
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
dotnet build tests/Proptastic.Tests -m:4 -v q
dotnet build tests/Proptastic.FSharp.Tests -m:4 -v q
for language in Tests FSharp.Tests; do
  class=Proptastic.$language.ShrinkingChallengeTests
  [ "$language" = Tests ] && class=Proptastic.Tests.Shrink.ShrinkingChallengeTests
  PROPTASTIC_CHALLENGE_SEEDS=$seeds PROPTASTIC_CHALLENGE_FROM=$from PROPTASTIC_CHALLENGE_OUT="$out/$language.txt" \
    dotnet "tests/Proptastic.$language/bin/Debug/net10.0/Proptastic.$language.dll" -class "$class" >/dev/null
done
echo "C#, seeds $from to $((from + seeds - 1)):"
cat "$out/Tests.txt"
echo
echo "F#, seeds $from to $((from + seeds - 1)):"
cat "$out/FSharp.Tests.txt"
