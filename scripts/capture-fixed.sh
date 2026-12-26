#!/bin/sh
# Runs the fixed bill, its pin kept, and writes what the run printed to docs/output/fixed/:
# proptastic.io's "How it works" ends on it, as it does on each edition's (its
# scripts/capture-fixed.sh). The seed is the site's, so a capture changes only when what's printed
# does. No test makes these, as the command isn't one CI has: run it after a change to the bill.
#
# Each runs through the proptastic command, on the PATH or in $PROPTASTIC, which must run C# and F#
# (proptastic-rs's `run` on dotnet), as a terminal 80 columns wide shows it: once to register the
# property, then in full and in colour, <edition>.ansi, and in full and plain, <edition>.txt.
#
#   just capture-fixed
set -eu
root=$(cd "$(dirname "$0")/.." && pwd)
proptastic=${PROPTASTIC:-proptastic}
seed=0x3a9b3a170143cbac
to=$root/docs/output/fixed
mkdir -p "$to"
export COLUMNS=80 DOTNET_CLI_UI_LANGUAGE=en
unset NO_COLOR FORCE_COLOR PROPTASTIC_AGENT PROPTASTIC_FORMAT PROPTASTIC_COLOR

# Each project, run where it is: the command's files go in its bin/proptastic, started afresh.
capture() {
  (
    cd "$root/docs/$1"
    rm -rf bin/proptastic
    "$proptastic" run --seed="$seed" > /dev/null 2>&1 || "$proptastic" run --seed="$seed"
    "$proptastic" run --seed="$seed" --format=full --color=always > "$to/$2.ansi"
    "$proptastic" run --seed="$seed" --format=full --color=never > "$to/$2.txt"
  )
}
capture BillFixed csharp
capture BillFixedFSharp fsharp

git -C "$root" status --short -- docs/output/fixed
