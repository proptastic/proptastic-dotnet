#!/bin/sh
# Runs the failing property in each of samples/frameworks' projects, one per test framework on
# the Microsoft Testing Platform and one under VSTest, against the library built from this clone, and writes what
# `dotnet test` printed for the failure to <project>/output.txt: the failure, up to its rerun line,
# with the test's time taken out so the file is the same run after run. Each output.txt shows the
# rerun line that framework's host gets; running that line must pick the one test again, which
# this checks too.
#
#   scripts/frameworks.sh          write the files again; read the diff
#   scripts/frameworks.sh check    and fail if any of them changed
#
# A project is a build of its own, as a reader's would be: samples/frameworks has its own
# Directory.Build.props, so none of the repository's settings reach it. vstest has a global.json
# of its own too, as the repository's sets every project below it on the Testing Platform. Each runs with one seed,
# from a fresh folder, so no saved counterexample replays.

set -eu
mode=${1:-write}
case $mode in write | check) ;; *)
  echo "usage: frameworks.sh [check]" >&2
  exit 2
  ;;
esac
root=$(cd "$(dirname "$0")/.." && pwd)
projects="xunit nunit nunit5 mstest vstest fsharp"
seed=0x5eed
scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT

# The failure as `dotnet test` prints it: from the failed test's line to the first rerun line,
# without the time it took, carriage returns, trailing spaces or the paths of this clone. MSTest writes the inner
# exception's message after the outer one's on its last line (" ---> …"), which is cut there.
failure() {
  sed 's/\x1b\[[0-9;]*[A-Za-z]//g' "$1" | awk '
    !on && /^(failed |  Failed )/ { on = 1; sub(/ \([0-9.]+m?s\)$/, ""); sub(/ \[[0-9.]+ m?s\]$/, "") }
    on && /^  from \// { next }
    on { sub(/\r$/, ""); sub(/ ---> .*$/, ""); sub(/[ \t]+$/, ""); print }
    on && /rerun: / { exit }'
}

# The command a rerun line says, without the seed: it must run the one test.
rerun() {
  sed -n "s/^.*rerun: PROPTASTIC_SEED=$seed //p" "$1" | sed 's/ ---> .*$//' | head -n 1
}

for project in $projects; do
  dir=$root/samples/frameworks/$project
  log=$scratch/$project.log
  (cd "$dir" && dotnet build -m:4 --nologo -v quiet >/dev/null)
  # the Testing Platform's terminal turned plain; VSTest's is plain when its output isn't one
  case $project in vstest) plain= ;; *) plain="--no-ansi --no-progress" ;; esac
  (cd "$dir" && PROPTASTIC_DIR=$scratch/$project PROPTASTIC_CORPUS=off PROPTASTIC_SEED=$seed \
    dotnet test --no-build $plain >"$log" 2>&1) && {
    echo "$project: the property passed; it should fail" >&2
    exit 1
  }
  failure "$log" >"$dir/output.txt"
  # an inherited test is a property of each class that runs it, named by that class (decision
  # 214): where a sample lists the events its run must write, each is there, and no other
  if [ -f "$dir/events.txt" ]; then
    written=$(ls "$scratch/$project/events" | sed 's/-[0-9a-f]*[.]json$//' | sort)
    if [ "$written" != "$(sort "$dir/events.txt")" ]; then
      echo "$project: the events written aren't events.txt's:" >&2
      echo "$written" >&2
      exit 1
    fi
  fi
  if [ ! -s "$dir/output.txt" ]; then
    echo "$project: no failure found in what dotnet test printed:" >&2
    cat "$log" >&2
    exit 1
  fi
  command=$(rerun "$log")
  case $command in "dotnet test "*) ;; *)
    echo "$project: no rerun line to run" >&2
    exit 1
    ;;
  esac
  again=$scratch/$project-again.log
  # the line as a reader pastes it, in the project's folder, against the build already there
  (cd "$dir" && PROPTASTIC_DIR=$scratch/$project-again PROPTASTIC_CORPUS=off PROPTASTIC_SEED=$seed \
    sh -c "$command --no-build" >"$again" 2>&1) || true
  # "total: 1" and "failed: 1" on the Testing Platform, "Failed:     1, …, Total:     1" under VSTest
  if ! grep -Eqi "total: *1(,|$)" "$again" || ! grep -Eqi "failed: *1(,|$)" "$again"; then
    echo "$project: the rerun line didn't run the one failing test: $command" >&2
    cat "$again" >&2
    exit 1
  fi
  rm -rf "$dir/bin" "$dir/obj"
done

if [ "$mode" = check ]; then
  git -C "$root" diff --exit-code -- samples/frameworks
fi
