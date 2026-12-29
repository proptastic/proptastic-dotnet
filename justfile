# The build's verbs, one word each, the same as proptastic-swift's and proptastic-rs's where they
# have them: `just` lists them. A recipe is one line over dotnet or a script, so the words outlive
# the tools beneath. They need the .NET 10 SDK on the PATH (global.json).

set minimum-version := "1.59.0"
set default-list
# A recipe's arguments reach its commands as "$@", each as it was typed.
set positional-arguments
export DOTNET_CLI_TELEMETRY_OPTOUT := "1"
export DOTNET_NOLOGO := "1"

# Turns on the commit message hook
[group('setup')]
setup:
    git config core.hooksPath .githooks

# Says what this repository is, how to try it and where things are
[group('setup')]
start-here:
    @cat .github/start-here.txt

# Times the library's run of a property, scenario by scenario, or those the arguments pick, in C#,
# or in F# with fsharp first: just bench list --slow, just bench fsharp steps
[group('run')]
[script('bash')]
bench *args:
    set -euo pipefail
    project=Proptastic.Bench
    if [ "${1:-}" = fsharp ]; then project=Proptastic.Bench.FSharp; shift; fi
    dotnet build --configuration Release --verbosity quiet "bench/$project" >&2
    "bench/$project/bin/Release/net10.0/$project" "$@"

# Compiles the library and its tests, every warning an error
[group('build')]
build:
    dotnet build Proptastic.slnx -m:12

# Formats the code: the C# by dotnet format, the F# by Fantomas, pinned in dotnet-tools.json
[group('check')]
fmt:
    dotnet build src/Proptastic.Generators -m:12
    dotnet format Proptastic.slnx
    dotnet tool restore
    dotnet fantomas src tests docs samples bench

# Checks the format and every analyzer, as errors, without the tests
[group('check')]
lint:
    # no build output in the repository: a built .dll, .pdb or package is the build's to make, and
    # one committed by mistake ships what nobody reviewed, a third party's without its licence
    ! git ls-files | grep -iE '\.(dll|pdb|nupkg|snupkg)$' || { echo 'lint: build output is tracked: git rm --cached it'; exit 1; }
    # each project in one of the solution's filters, as CI tests each filter in a job of its own
    sh scripts/solution-filters.sh
    # the step builder first: format compiles the tests with it, and a fresh clone hasn't built it
    dotnet build src/Proptastic.Generators -m:12
    dotnet format Proptastic.slnx --verify-no-changes
    # the F# in every folder, so a new project is checked without being listed: Fantomas skips
    # build output
    dotnet tool restore
    dotnet fantomas --check src tests docs samples bench
    # the F#'s shape: rule 16's limits and FSharpLint's other rules, as fsharplint.json sets them
    sh scripts/fsharplint.sh
    # every file compiled again, so each analyzer sees all of it: cleaned first, then built, as a
    # parallel --no-incremental build cleans a project again each time one that references it
    # rebuilds, mid-build, as Proptastic.Cover's three referencers did
    dotnet clean Proptastic.slnx -m:12 -v q
    dotnet build Proptastic.slnx -m:12

# Runs the tests, or those the arguments pick: just test --filter-class '*SeedTests'
[group('check')]
test *args:
    dotnet test --solution Proptastic.slnx "$@"

# Runs the library's tests alone, every project in src and tests: Proptastic.Library.slnf
[group('check')]
test-library *args:
    dotnet test --solution Proptastic.Library.slnf "$@"

# Runs the docs' tests alone, every project in docs: Proptastic.Docs.slnf
[group('check')]
test-docs *args:
    dotnet test --solution Proptastic.Docs.slnf "$@"

# The export runs after the captures, as it reads them: in one run it could read one unwritten.
# Writes the docs' captures and docs/csharp.json again, from a run: read the diff
[group('check')]
docs-output:
    PROPTASTIC_DOCS_WRITE=1 dotnet test --project docs/Proptastic.Docs --filter-not-class Proptastic.Docs.Support.ExportTests
    PROPTASTIC_DOCS_WRITE=1 dotnet test --project docs/Proptastic.Docs --no-build --filter-class Proptastic.Docs.Support.ExportTests

# Measures the shrinking challenge in C# and F#, 1,000 seeds from 1,001: just challenge [seeds] [from]
[group('check')]
challenge *args:
    sh scripts/challenge.sh "$@"

# Measures the evaluating shrinking benchmark in C# and F#, 20 seeds a task, and prints the docs'
# table for each: just evaluating [seeds] [--portable]
[group('check')]
evaluating *args:
    sh scripts/evaluating.sh "$@"

# Lists each package with a known vulnerability, direct or transitive, in the solution and the
# framework samples, and fails if there's one
[group('check')]
audit:
    sh scripts/audit.sh

# Mutation tests Proptastic.Zones with Stryker.NET into artifacts/mutation: which changes the
# tests catch; about ten minutes, so the nightly mutation workflow runs it, not a pull request
[group('check')]
mutate *args:
    sh scripts/mutate.sh "$@"

# Measures what the library's tests cover of src, C# and F#, line and branch, into
# artifacts/coverage; `just coverage check` fails below the floors scripts/coverage.sh sets
[group('check')]
coverage *args:
    sh scripts/coverage.sh "$@"

# Checks the commit hooks against their own cases
[group('check')]
hooks:
    sh .githooks/test-commit-msg

# Runs the failing property under each test framework in samples/frameworks, writing what
# `dotnet test` printed to its output.txt and running its rerun line; `just frameworks check`
# fails if any of it changed
[group('docs')]
frameworks *args:
    sh scripts/frameworks.sh "$@"

# Packs every package into a scratch folder and checks each holds what NuGet's readers expect:
# author, licence, URLs, README, tags, SourceLink and symbols; it never publishes
[group('check')]
package:
    sh scripts/package.sh

# Runs the fixed bill proptastic.io ends on, writing what it printed to docs/output/fixed/: C#'s
# through the proptastic command, on the PATH or in $PROPTASTIC, and F#'s through dotnet test
[group('docs')]
capture-fixed:
    sh scripts/capture-fixed.sh

# Builds the API reference from the /// doc comments with docfx into artifacts/reference,
# failing on any warning; it builds only, publishing is a release's
[group('docs')]
docs:
    sh scripts/docs.sh

# Runs the tests, and the F# package's, against the .NET Standard 2.1 builds, Unity's, on .NET 10:
# every test but those that need what that build hasn't (tests/Proptastic.Tests/Isolation/Needs.cs), each
# Builds/transcript.txt holding both builds to the same draws, shrinks and files
[group('check')]
test-portable *args:
    dotnet build tests/Proptastic.Tests -p:ProptasticPortable=true -m:12
    dotnet tests/Proptastic.Tests/bin/portable/Debug/net10.0/Proptastic.Tests.dll -trait- "Needs=net-types" -trait- "Needs=switch-points" "$@"
    dotnet build tests/Proptastic.FSharp.Tests -p:ProptasticPortable=true -m:12
    dotnet tests/Proptastic.FSharp.Tests/bin/portable/Debug/net10.0/Proptastic.FSharp.Tests.dll

# The Unity package's tests in Unity's editor, on Mono: needs an activated licence (unity/README.md)
[group('unity')]
unity-test editor *args:
    sh scripts/unity.sh test "{{editor}}" {{args}}

# The same tests in a Windows player built with IL2CPP
[group('unity')]
unity-player editor *args:
    sh scripts/unity.sh player "{{editor}}" {{args}}

# Everything a pull request needs to pass: the format, the analyzers, the hooks and the tests,
# against both of the library's builds
[group('check')]
check: lint hooks test test-portable

# The docs' tests take as long as the rest together, so CI runs them in a job beside the rest's.
# What CI runs on every pull request, `just check`, as two jobs side by side
[group('ci')]
ci: ci-library ci-docs

# CI's first job: the format, the analyzers, the hooks and the library's tests on both builds
[group('ci')]
ci-library: lint hooks test-library test-portable

# CI's second job: the docs' tests
[group('ci')]
ci-docs: test-docs

# Prints the next release's changelog section, as it would read
[group('release')]
changelog-preview *args:
    sh scripts/changelog.sh preview "$@"

# Checks the changelog's entries, and that only a release edits CHANGELOG.md
[group('release')]
changelog-check *args:
    sh scripts/changelog.sh check "$@"
