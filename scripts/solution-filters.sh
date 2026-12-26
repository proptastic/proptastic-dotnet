#!/bin/sh
# Checks that every project of Proptastic.slnx is in exactly one of its two filters: CI tests
# Proptastic.Library.slnf and Proptastic.Docs.slnf in jobs of their own, side by side, so a
# project in neither would be built there but never tested, and one in both tested twice.
#
#   sh scripts/solution-filters.sh
set -eu
projects() {
  grep -oE '[A-Za-z0-9_./-]+\.(cs|fs)proj' "$@" | sed 's/^[^:]*://' | sort
}
whole=$(projects Proptastic.slnx)
filtered=$(projects Proptastic.Library.slnf Proptastic.Docs.slnf)
if [ "$whole" != "$filtered" ]; then
  echo "solution-filters: Proptastic.slnx's projects, then its filters' together:" >&2
  printf '%s\n' "$whole" > "${TMPDIR:-/tmp}/slnx.$$"
  printf '%s\n' "$filtered" | diff "${TMPDIR:-/tmp}/slnx.$$" - >&2 || true
  rm -f "${TMPDIR:-/tmp}/slnx.$$"
  echo "solution-filters: put each project in Proptastic.Library.slnf or Proptastic.Docs.slnf, once" >&2
  exit 1
fi
