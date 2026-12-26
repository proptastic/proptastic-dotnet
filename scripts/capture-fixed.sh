#!/bin/sh
# Runs the fixed bill, its pin kept, and writes what the run printed to docs/output/fixed/:
# proptastic.io's "How it works" ends on it, as it does on each edition's (its
# scripts/capture-fixed.sh). The seed is the site's, so a capture changes only when what's printed
# does. No test makes these, as the command isn't one CI has: run it after a change to the bill.
#
# C#'s runs through the proptastic command, on the PATH or in $PROPTASTIC, which must run C#
# (proptastic-rs's `run` on dotnet, #318), as a terminal 80 columns wide shows it: once to register
# the property, then in full and in colour, csharp.ansi, and in full and plain, csharp.txt.
#
# F#'s can't: the command runs a .slnx, .sln or .csproj whose project depends on Proptastic, and
# an F# project is a .fsproj that depends on Proptastic.FSharp. So fsharp.txt is what `dotnet
# test --output detailed` prints of the pass, the nearest a reader sees without the command: its
# `passed` line and the run's summary, the times masked.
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

# The C# project, run where it is: the command's files go in its bin/proptastic, started afresh.
(
  cd "$root/docs/BillFixed"
  rm -rf bin/proptastic
  "$proptastic" run --seed="$seed" > /dev/null 2>&1 || "$proptastic" run --seed="$seed"
  "$proptastic" run --seed="$seed" --format=full --color=always > "$to/csharp.ansi"
  "$proptastic" run --seed="$seed" --format=full --color=never > "$to/csharp.txt"
)

# The F# project's pass, as `dotnet test` prints it: from its `passed` line to the summary's last,
# without the lines naming the assembly's path; each time a run takes shown as 0ms.
PROPTASTIC_SEED=$seed dotnet test --project "$root/docs/BillFixedFSharp" --no-ansi --no-progress \
  --output detailed |
  sed -n '/^passed /,/^  duration: /p' |
  grep -v -e '^  from ' -e "$root" |
  sed -E 's/\([0-9][0-9hms .]*\)$/(0ms)/; s/^(  duration: ).*/\10ms/' > "$to/fsharp.txt"

git -C "$root" status --short -- docs/output/fixed
