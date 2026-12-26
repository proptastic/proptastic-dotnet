#!/bin/sh
# Measures the evaluating shrinking benchmark in C# and F#, as Rust's was: each of its 167 tasks
# from 20 seeds, four processes sharing them, and prints the docs' table for each edition: per
# program and way of drawing, the tasks, the failures shrunk, how many ended at a smallest, the
# typical (median) and average distance from the nearest smallest before and after, and the
# average and most runs a shrink took. A test run measures one seed of every few tasks.
#
#   scripts/evaluating.sh [seeds] [--portable]   # scripts/evaluating.sh 20
set -eu
seeds=${1:-20}
build=bin/Release/net10.0
flags=
if [ "${2:-}" = --portable ]; then
  build=bin/portable/Release/net10.0
  flags=-p:ProptasticPortable=true
fi
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
for language in Tests FSharp.Tests; do
  # shellcheck disable=SC2086 # the flags are words, or none
  dotnet build "tests/Proptastic.$language" -c Release -m:4 -v q $flags
done

# Prints the table of the lines in $1, as the docs show it.
table() {
  awk -F '\t' '
    function median(values, count,   i, j, held) {
      for (i = 2; i <= count; i++) {
        held = values[i]
        for (j = i - 1; j >= 1 && values[j] > held; j--) values[j + 1] = values[j]
        values[j + 1] = held
      }
      return count % 2 ? values[(count + 1) / 2] : (values[count / 2] + values[count / 2 + 1]) / 2
    }
    $1 ~ /^(bst|rbt|stlc|fsub)$/ && $6 != "Further" {
      row = $1 " " $2
      if (!((row, $3, $4) in task)) { task[row, $3, $4] = 1; tasks[row]++ }
      if ($6 == "Unsolved") next
      shrunk[row]++; runs[row] += $11; if ($11 > most[row]) most[row] = $11
      if ($6 == "Unknown") next
      scored[row]++; smallest[row] += $6 == "Smallest"
      before[row, scored[row]] = $9; after[row, scored[row]] = $10
      beforeSum[row] += $9; afterSum[row] += $10
    }
    END {
      split("bst Built|bst Valid|bst Any|rbt Built|rbt Valid|rbt Any|stlc Valid|stlc Any|fsub Valid|fsub Any", rows, "|")
      split("Search trees, built by inserts|Search trees, drawn whole|Search trees, by type|" \
        "Red-black trees, built by inserts|Red-black trees, drawn whole|Red-black trees, by type|" \
        "Lambda terms, well typed|Lambda terms, by type|System F, well typed|System F, by type", names, "|")
      print "| Failing input | Tasks | Failures shrunk | At a smallest | Share | Typical before | and after | Average before | and after | Average runs | Most runs |"
      print "|---|---|---|---|---|---|---|---|---|---|---|"
      for (r = 1; r <= 10; r++) {
        row = rows[r]
        if (!scored[row]) continue
        for (i = 1; i <= scored[row]; i++) { b[i] = before[row, i]; a[i] = after[row, i] }
        printf "| %s | %d | %d | %d | %.0f%% | %g | %g | %.1f | %.1f | %.0f | %d |\n", names[r], tasks[row],
          shrunk[row], smallest[row], 100 * smallest[row] / scored[row], median(b, scored[row]),
          median(a, scored[row]), beforeSum[row] / scored[row], afterSum[row] / scored[row],
          runs[row] / shrunk[row], most[row]
      }
    }' "$1"
}

for language in Tests FSharp.Tests; do
  class=Proptastic.$language.EvaluatingShrinkingTests
  [ "$language" = Tests ] && class=Proptastic.Tests.Shrink.EvaluatingShrinkingTests
  for part in 1 2 3 4; do
    PROPTASTIC_CHALLENGE_SEEDS=$seeds PROPTASTIC_CHALLENGE_PART=$part/4 \
      PROPTASTIC_CHALLENGE_OUT="$out/$language-$part.tsv" \
      dotnet "tests/Proptastic.$language/$build/Proptastic.$language.dll" -class "$class" >"$out/$language-$part.log" &
  done
  wait
  cat "$out/$language"-*.tsv >"$out/$language.tsv"
  # PROPTASTIC_CHALLENGE_KEEP=prefix keeps each edition's lines, prefix-Tests.tsv and the like.
  if [ -n "${PROPTASTIC_CHALLENGE_KEEP:-}" ]; then
    cp "$out/$language.tsv" "$PROPTASTIC_CHALLENGE_KEEP-$language.tsv"
  fi
done

echo "C#, $seeds seeds:"
table "$out/Tests.tsv"
echo
echo "F#, $seeds seeds:"
table "$out/FSharp.Tests.tsv"
